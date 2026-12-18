// The browser side of Polhem.Markdown.Blazor's MarkdownEditor, which loads it. A native textarea takes the input; its
// text is transparent, and this module draws the same text with colors on the layer behind it, from the spans the
// component's scan found. The textarea belongs to the user: the module reads each edit from it and sends the change to
// the component, and only writes to it for a command (a format, continuing a list, indenting, a marker typed or an
// address pasted over the selection, moving between the cells of a table), an undo, a redo, a change
// or a preview the host makes, or a text the host sets. It also handles the toolbar the component renders above the
// text: its clicks and keys, and the state of its undo and redo buttons, whose history the module keeps. The host's range
// marks and a pending preview are drawn on the layer with the colors, and move with the edits, as are the matches of a
// find, which the component finds and its find bar drives (polhem-dev/polhem-markdown#164).

const editors = new WeakMap();
const isMac = /Mac|iPhone|iPad/.test(navigator.platform);

// A message from the browser to a server may not exceed 32 KB by default (SignalR's MaximumReceiveMessageSize), so a
// large edit, such as a paste, goes in parts well below it.
const part = 8000;

// Typing in a row is one step to undo, until it pauses this long.
const joinWithin = 1000;
const historyLimit = 500;

// Native input that joins the step before it when typed in a row.
const typing = { insertText: 1, deleteContentBackward: 1, deleteContentForward: 1, deleteWordBackward: 1, deleteWordForward: 1 };

// Native input held back while a command waits for its answer, and typed after it.
const replayable = { insertText: 1, insertLineBreak: 1, insertParagraph: 1, deleteContentBackward: 1, deleteContentForward: 1, insertFromPaste: 1 };

// The format shortcuts, with Ctrl, or Command on a Mac. The names are those of MarkdownFormat.
const shortcuts = { b: "Bold", i: "Italic", k: "Link", e: "InlineCode" };

// The commands that only change the selection, whose new selection is scrolled into view.
const selectionCommands = new Set(["expandSelection", "shrinkSelection"]);

// The start of a line that is a list item, up to the caret: a bullet or a number, then a space.
const listItem = /^\s*(?:[-*+]|\d+[.)])\s/;

// The characters that wrap a selection when typed over it. IMPORTANT: MarkdownFormatter.WrapMarkers holds the same
// characters, and MarkdownFormatterInputTests checks the two agree.
const wrapMarkers = "*_`~[(";

// Pasted text that may be an address, which the component may make a link of: a scheme, then no white space. NOTE: longer
// text is pasted as usual without asking, as a call to a server may not exceed 32 KB (see `part`) and an address that long
// is not one a person pastes.
const maybeAddress = /^[A-Za-z][A-Za-z0-9+.-]*:\S+$/;
const addressLimit = 2048;

// A line that may be a row of a pipe table: it has a bar that is not escaped. Whether a bar is in inline code is left to
// the component, which decides with MarkdownFormatter.MoveTableCell.
const tableBar = /(^|[^\\])\|/;
const delimiterCell = /^\s*:?-+:?\s*$/;

// The opening of a fenced code block, which also closes one.
const fenceOpening = /^ {0,3}(`{3,}|~{3,})/;

// The space between the find bar and the edge of the text, as in the Avalonia editor.
const findBarMargin = 8;

// A selection longer than this is not offered to the find bar: it is not a text a person searches for, and a call to a
// server may not exceed 32 KB (see `part`).
const findQueryLimit = 1000;

// `settings` holds whether the editor takes the keys of find (MarkdownEditor.HandleFindShortcuts) and its line spacing,
// in that order, as an array the component's trimmed WebAssembly build can serialize.
export function init(root, component, text, kindClasses, reportScroll = false, reportView = false, settings = []) {
  const [findKeys = true, lineSpacing = 0] = settings;
  const textarea = root.querySelector("textarea"), layer = root.querySelector("pre");
  const editor = {
    root, textarea, layer, component, kindClasses,
    local: text, version: 0, pending: [], unsent: [], base: [], spans: [], lines: [],
    composing: false, compositionStart: null, selectionBefore: [0, 0], undo: [], redo: [],
    busy: false, replaying: false, queue: [], generation: 0,
    reportScroll, frame: 0, firstVisible: -1,
    reportView, viewFrame: 0, selectionFrame: 0, reportedSelection: [0, 0],
    marks: [], preview: null, reportedPreview: null,
    find: null, findKeys, lineSpacing,
  };
  const on = (type, handler) => textarea.addEventListener(type, handler);
  on("input", e => onInput(editor, e));
  on("beforeinput", e => onBeforeInput(editor, e));
  on("keydown", e => onKeyDown(editor, e));
  on("paste", e => onPaste(editor, e));
  on("copy", e => onCopy(editor, e, false));
  on("cut", e => onCopy(editor, e, true));
  // NOTE: not every browser fires `selectionchange` on a textarea, so the keys and the mouse that move the caret are
  // watched as well. The report waits for the next frame, so a burst of these is one report.
  for (const type of ["selectionchange", "select", "keyup", "mouseup", "focus"]) on(type, () => scheduleSelectionReport(editor));
  on("compositionstart", () => {
    editor.composing = true;
    editor.compositionStart = { text: editor.local, selection: selection(textarea) };
  });
  on("compositionend", e => {
    editor.composing = false;
    onInput(editor, e);
    endComposition(editor);
  });
  on("scroll", () => {
    // NOTE: the layer itself does not scroll sideways: the text of each line moves instead, so the line numbers in the
    // gutter stay put and the text never slides under them.
    layer.scrollTop = textarea.scrollTop;
    layer.style.setProperty("--pmd-scroll-left", -textarea.scrollLeft + "px");
    scheduleReport(editor);
    scheduleViewReport(editor);
  });
  // The layer covers the editor but for the textarea's scroll bars. NOTE: the sizes are left to the browser, as the
  // gutter's width has a fraction a size in whole pixels would round off, and lines would then wrap apart.
  editor.resize = new ResizeObserver(() => {
    layer.style.width = "calc(100% - " + (textarea.offsetWidth - textarea.clientWidth) + "px)";
    layer.style.height = "calc(100% - " + (textarea.offsetHeight - textarea.clientHeight) + "px)";
    // The find bar keeps clear of the scroll bars.
    root.style.setProperty("--pmd-scrollbar-width", textarea.offsetWidth - textarea.clientWidth + "px");
    root.style.setProperty("--pmd-scrollbar-height", textarea.offsetHeight - textarea.clientHeight + "px");
    // The width the text's column is centred in: the text's area but for the scroll bar (MarkdownEditor.TextMaxWidth).
    const area = textarea.parentElement?.clientWidth;
    if (area) root.style.setProperty("--pmd-body-width", area - (textarea.offsetWidth - textarea.clientWidth) + "px");
    measureFont(editor);
    layoutToolbar(editor);
    scheduleViewReport(editor);
  });
  editor.resize.observe(textarea);
  measureFont(editor);
  // A web font that loads later has another natural line height, and may be proportional where the fallback is not.
  void globalThis.document?.fonts?.ready.then(() => { if (editors.has(root)) measureFont(editor); });

  // NOTE: the toolbar's events are taken on the root, as the component adds and removes the toolbar with ShowToolbar.
  root.addEventListener("mousedown", e => {
    // Pressing a button would take the focus, and with it the selection the button acts on, from the textarea.
    if (toolbarButton(e) || menuEntry(e)) e.preventDefault();
    // A press on the gutter, beside the textarea, keeps the focus in the text rather than dropping it.
    else if (e.target === textarea.parentElement) {
      e.preventDefault();
      textarea.focus({ preventScroll: true });
    }
  });
  root.addEventListener("click", e => {
    const button = toolbarButton(e), entry = menuEntry(e);
    if (button?.classList.contains("pmd-editor-more")) {
      // A press with the keyboard, which has no pointer position, puts the focus in the menu.
      if (editor.menuOutside) closeMenu(editor, false);
      else openMenu(editor, e.detail === 0);
    } else if (button && !button.disabled) onToolbarButton(editor, button);
    else if (entry && !entry.disabled) {
      closeMenu(editor, false);
      onToolbarButton(editor, entry);
    }
  });
  root.addEventListener("keydown", e => {
    if (menuEntry(e)) onMenuKey(editor, e);
    else if (toolbarButton(e)?.classList.contains("pmd-editor-more") && e.key === "ArrowDown") {
      e.preventDefault();
      openMenu(editor, true);
    } else if (toolbarButton(e)) onToolbarKey(editor, e);
    else if (e.target?.closest?.(".pmd-editor-find")) onFindBarKey(editor, e);
  });
  // The component sets read-only on the textarea; undo and redo follow it.
  editor.readOnlyWatch = new MutationObserver(() => updateHistoryButtons(editor));
  editor.readOnlyWatch.observe(textarea, { attributes: true, attributeFilter: ["readonly"] });
  editors.set(root, editor);
  refreshToolbar(root);

  // Text typed before the module loaded is kept, and sent as an edit.
  if (textarea.value !== text) onInput(editor, null);
  render(editor);
  root.classList.add("pmd-editor-ready");
  scheduleReport(editor);
  scheduleSelectionReport(editor);
}

export function dispose(root) {
  const editor = editors.get(root);
  if (!editor) return;
  editor.resize.disconnect();
  editor.readOnlyWatch.disconnect();
  closeMenu(editor, false);
  editors.delete(root);
}

// Whether the module tells the component which text is at the top as the editor scrolls.
export function watchScroll(root, report) {
  const editor = editors.get(root);
  if (!editor) return;
  editor.reportScroll = report;
  editor.firstVisible = -1;
  scheduleReport(editor);
}

// Scrolls the editor so the line holding `offset` is at its top, moved down as far into a wrapped line as the offset is.
export function scrollToSource(root, offset) {
  const editor = editors.get(root);
  if (!editor) return;
  const text = editor.local, at = Math.min(Math.max(offset, 0), text.length);
  const index = count(text, "\n", at), line = editor.layer.children[index];
  if (!line) return;
  const lineStart = text.lastIndexOf("\n", at - 1) + 1, lineEnd = text.indexOf("\n", at);
  const lineLength = (lineEnd < 0 ? text.length : lineEnd) - lineStart;
  const { top, height } = lineBox(editor, line);
  const fraction = lineLength ? (at - lineStart) / lineLength : 0;
  editor.textarea.scrollTop = top + fraction * height - paddingTop(editor);
}

// Moves the focus to the textarea without scrolling it, so the focus does not undo a scroll to the source.
export function focus(root) {
  editors.get(root)?.textarea.focus({ preventScroll: true });
}

// Puts the caret at `offset`, with nothing selected.
export function setCaret(root, offset) {
  const editor = editors.get(root);
  if (!editor) return;
  const at = Math.min(Math.max(offset, 0), editor.local.length);
  editor.textarea.setSelectionRange(at, at);
}

// Replaces the text with one the host set, which also clears the undo history.
export function setText(root, text) {
  const editor = editors.get(root);
  if (!editor || editor.local === text) return;
  editor.textarea.value = text;
  editor.local = text;
  editor.generation++;
  editor.queue.length = 0;
  editor.pending.length = 0;
  editor.unsent.length = 0;
  editor.spans = [];
  editor.undo.length = 0;
  editor.redo.length = 0;
  editor.marks = [];
  // The component finds again in the new text and sends the matches.
  if (editor.find) editor.find = { matches: [], current: null };
  if (editor.preview) endPreview(editor);
  render(editor);
  updateHistoryButtons(editor);
  scheduleSelectionReport(editor);
}

// Selects from `start` to `end` and scrolls the selection into view, without taking the focus.
export function select(root, start, end) {
  const editor = editors.get(root);
  if (!editor) return;
  const length = editor.local.length;
  start = Math.min(Math.max(start, 0), length);
  end = Math.min(Math.max(end, start), length);
  editor.textarea.setSelectionRange(start, end);
  editor.reportedSelection = [start, end];
  reveal(editor, end);
}

// Makes `changes`, each [start, end, text] in the text as it was after edit `version`, ordered and apart, as one step to
// undo. They are moved past the edits made since; if one of those changed a range, nothing is made and the answer is
// null. Otherwise the answer is the selection after the changes, as the change methods below answer.
export function replace(root, version, changes) {
  const editor = editors.get(root);
  if (!editor) return null;
  return whenIdle(editor, () => {
    const mapped = mapChanges(editor, version, changes);
    if (!mapped) return null;
    applyChanges(editor, mapped, "command");
    return answer(editor);
  });
}

// Adds the mark `id` from `start` to `end` in the text as it was after edit `version`. `style` is a value of
// MarkdownRangeMarkStyle, and `color` a CSS color the component has checked.
export function addMark(root, id, version, start, end, style, color) {
  const editor = editors.get(root);
  if (!editor) return;
  const mark = { id, start, end, style, color };
  for (const edit of editsSince(editor, version)) moveRange(mark, edit);
  if (mark.end > mark.start) {
    editor.marks.push(mark);
    editor.marks.sort((a, b) => a.start - b.start || a.id - b.id);
    render(editor);
  }
}

// Removes the marks whose ids are given, or every mark when none is.
export function removeMarks(root, ids = null) {
  const editor = editors.get(root);
  if (!editor) return;
  const removed = ids && new Set(ids);
  editor.marks = removed ? editor.marks.filter(mark => !removed.has(mark.id)) : [];
  render(editor);
}

// Shows the replacement of `start` to `end`, in the text as it was after edit `version`, with `text`: the text is
// inserted after the range, which is struck through, until the preview is accepted or rejected. The answer is null when
// an edit made since changed the range.
export function previewReplace(root, id, version, start, end, text) {
  const editor = editors.get(root);
  if (!editor) return null;
  return whenIdle(editor, () => {
    if (editor.preview?.applied) return null;
    const mapped = mapChanges(editor, version, [[start, end, ""]]);
    if (!mapped) return null;
    const [[from, to]] = mapped;
    // An undone preview, which a redo could bring back, ends: the insertion clears what there is to redo.
    if (editor.preview) endPreview(editor);
    const step = applyChanges(editor, [[to, to, text]], "preview");
    const span = { os: from, ps: to, pl: text.length };
    const preview = { id, text, span, initial: { ...span }, applied: true, ended: false };
    step.preview = preview;
    editor.preview = preview;
    render(editor);
    reportPreview(editor);
    return answer(editor);
  });
}

// Accepts or rejects the preview `id`. The edits made since it started stay in the undo history, rewritten for the text
// without the proposed text; accepting adds the replacement as one step after them, and rejecting adds nothing.
export function resolvePreview(root, id, accept) {
  const editor = editors.get(root);
  if (!editor) return null;
  return whenIdle(editor, () => {
    const preview = editor.preview;
    if (!preview || preview.id !== id || !preview.applied) return null;
    resolve(editor, preview, accept);
    return answer(editor);
  });
}

// Where `start` to `end` is on the screen, as [left, top, width, height] from the editor's top left corner, or null when
// none of it is in view. Of a range partly in view, the box covers the part in view.
export function textBounds(root, start, end) {
  const editor = editors.get(root);
  if (!editor) return null;
  const rects = rangeRects(editor, start, end);
  const view = editor.textarea.getBoundingClientRect(), padding = paddingTop(editor);
  const top = view.top, bottom = view.top + editor.textarea.clientHeight;
  let box = null;
  for (const rect of rects) {
    if (rect.top + rect.height < top + padding / 2 || rect.top > bottom) continue;
    box = box
      ? { left: Math.min(box.left, rect.left), top: Math.min(box.top, rect.top),
        right: Math.max(box.right, rect.left + rect.width), bottom: Math.max(box.bottom, rect.top + rect.height) }
      : { left: rect.left, top: rect.top, right: rect.left + rect.width, bottom: rect.top + rect.height };
  }
  if (!box) return null;
  const origin = editor.root.getBoundingClientRect();
  return [box.left - origin.left, box.top - origin.top, box.right - box.left, box.bottom - box.top];
}

// Whether the module tells the component when the text may have moved on the screen.
export function watchView(root, report) {
  const editor = editors.get(root);
  if (editor) editor.reportView = report;
}

// Shows the matches of a find, `matches` holding the start and the end of each in turn, in the text as it was after edit
// `version`. They are moved past the edits made since, and then with each edit, until the component sends others. With
// `select`, the match at `current` is selected and scrolled into view, clear of the find bar. The answer is the selection.
export function showFind(root, version, matches, current, select) {
  const editor = editors.get(root);
  if (!editor) return null;
  const edits = editsSince(editor, version), found = [];
  for (let index = 0; index + 1 < matches.length; index += 2) {
    const match = { start: matches[index], end: matches[index + 1] };
    for (const edit of edits) moveRange(match, edit);
    found.push(match);
  }
  const currentMatch = found[current] ?? null;
  editor.find = { matches: found.filter(match => match.end > match.start), current: currentMatch };
  render(editor);
  if (select && currentMatch && currentMatch.end > currentMatch.start) {
    editor.textarea.setSelectionRange(currentMatch.start, currentMatch.end);
    revealMatch(editor, currentMatch.start, currentMatch.end);
  }
  return answer(editor);
}

// Takes the matches of a find away, and the focus from the find bar back to the text, as the bar closes.
export function endFind(root) {
  const editor = editors.get(root);
  if (!editor) return;
  editor.find = null;
  render(editor);
  const bar = findBar(editor);
  if (bar && globalThis.document && bar.contains(document.activeElement)) editor.textarea.focus({ preventScroll: true });
  bar?.removeAttribute("data-pmd-at");
}

// Sets the height of a line as a multiple of the font's natural line height, as MarkdownEditor.LineSpacing says, or 0 to
// leave it to the stylesheet.
export function lineSpacing(root, factor) {
  const editor = editors.get(root);
  if (!editor) return;
  editor.lineSpacing = factor;
  applyLineSpacing(editor);
}

// What the module measures of the editor's font: its natural line height, for a line spacing, and whether it is
// proportional.
function measureFont(editor) {
  applyLineSpacing(editor);
  detectProportional(editor);
}

// Whether the editor's font is proportional (polhem-dev/polhem-markdown#169), which a row of narrow letters and a row of
// wide ones tell. The stylesheet then draws bold and italic in the layer without changing the width of the text, as the
// textarea's own text, which has neither, would no longer line up with it.
function detectProportional(editor) {
  const body = editor.textarea.parentElement;
  if (!body?.append) return;
  const width = letters => {
    const probe = document.createElement("span");
    probe.textContent = letters;
    probe.style.cssText = "position:absolute;visibility:hidden;white-space:pre";
    body.append(probe);
    const measured = probe.getBoundingClientRect().width;
    probe.remove();
    return measured;
  };
  if (Math.abs(width("iiiiiiiiii") - width("WWWWWWWWWW")) > 1) body.setAttribute("data-pmd-proportional", "");
  else body.removeAttribute("data-pmd-proportional");
}

// The font's natural line height is what CSS calls `normal`, which a calculation cannot take, so it is measured: a line
// of the editor's font, laid out beside the text and taken away at once.
function applyLineSpacing(editor) {
  const style = editor.root.style, body = editor.textarea.parentElement;
  if (!editor.lineSpacing || editor.lineSpacing <= 0 || !body?.append) {
    style.removeProperty?.("--pmd-editor-line-height");
    return;
  }
  const probe = document.createElement("span");
  probe.textContent = "X";
  probe.style.cssText = "position:absolute;visibility:hidden;white-space:pre;line-height:normal";
  body.append(probe);
  const natural = probe.getBoundingClientRect().height;
  probe.remove();
  if (natural > 0) style.setProperty("--pmd-editor-line-height", natural * editor.lineSpacing + "px");
}

// Whether the editor opens find and replace on their keys, as MarkdownEditor.HandleFindShortcuts says.
export function findKeys(root, handle) {
  const editor = editors.get(root);
  if (editor) editor.findKeys = handle;
}

// Moves the focus to the find bar's text box, or to the replacement's, and selects what it holds.
export function focusFind(root, replace) {
  const field = root.querySelector(replace ? ".pmd-editor-find-replace" : ".pmd-editor-find-field");
  field?.focus();
  field?.select();
}

function findBar(editor) {
  return editor.root.querySelector(".pmd-editor-find");
}

// What a key in the text does to find, or null: the command shortcut with F finds, Ctrl+H (Option+Cmd+F on a Mac)
// replaces, and F3 and Shift+F3 go through the matches, as in the Avalonia editor.
function findKeyAction(editor, e) {
  const letter = e.key.length === 1 ? e.key.toLowerCase() : "";
  // NOTE: with Option held a Mac types another character for F, so the key's code says which key it is.
  const isF = letter === "f" || e.code === "KeyF";
  const command = isMac ? e.metaKey && !e.ctrlKey : e.ctrlKey && !e.metaKey;
  if (command && !e.altKey && !e.shiftKey && isF) return "open";
  if (isMac ? command && e.altKey && !e.shiftKey && isF : command && !e.altKey && !e.shiftKey && letter === "h") return "openReplace";
  if (e.key === "F3" && !e.ctrlKey && !e.metaKey && !e.altKey && editor.find?.matches.length) {
    return e.shiftKey ? "previous" : "next";
  }
  return null;
}

// Asks the component to carry out a key of find, with the selection, on one line, as the text to find.
function askFind(editor, action) {
  const { selectionStart: start, selectionEnd: end } = editor.textarea;
  const selected = editor.local.slice(start, end);
  const query = selected && selected.length <= findQueryLimit && !selected.includes("\n") ? selected : null;
  editor.component.invokeMethodAsync("FindKey", action, query).catch(() => { /* The component is gone. */ });
}

// The keys of the find bar: Enter goes to the next match and Shift+Enter to the previous one; in the replacement's text
// box Enter replaces the current match, and with the command key every match; Escape closes the bar.
function onFindBarKey(editor, e) {
  const command = isMac ? e.metaKey : e.ctrlKey, inReplace = !!e.target.closest(".pmd-editor-find-replace");
  let action = null;
  if (e.key === "Enter" && inReplace) action = command ? "replaceAll" : "replace";
  else if (e.key === "Enter" || e.key === "F3") action = e.shiftKey ? "previous" : "next";
  else if (e.key === "Escape") action = "close";
  else if (command && !e.altKey && (e.key.toLowerCase() === "f" || e.code === "KeyF")) action = "open";
  if (!action) return;
  // NOTE: Enter would also submit a form the editor is in, and the command key with F open the browser's find.
  e.preventDefault();
  editor.component.invokeMethodAsync("FindKey", action, null).catch(() => { /* The component is gone. */ });
}

// Scrolls a match into view, a third of the way down, when it is out of view or under the find bar, so it does not sit
// at the very edge. When scrolling cannot take it out from under the bar, as on the first lines of the text with the bar
// at the top, the bar moves to the other edge of the text and stays there until a match is under it there, as in the
// Avalonia editor (polhem-dev/polhem-markdown#108).
function revealMatch(editor, start, end) {
  const rects = rangeRects(editor, start, end);
  if (!rects.length) {
    reveal(editor, end);
    return;
  }
  const textarea = editor.textarea, layerBox = editor.layer.getBoundingClientRect(), scrolled = editor.layer.scrollTop;
  const top = rects[0].top - layerBox.top + scrolled;
  const bottom = Math.max(...rects.map(rect => rect.top + rect.height)) - layerBox.top + scrolled;
  const bar = findBar(editor), atBottom = bar?.getAttribute("data-pmd-at") === "bottom";
  const covered = bar ? bar.offsetHeight + findBarMargin : 0, view = textarea.clientHeight;
  let offset = textarea.scrollTop;
  const clearTop = atBottom ? 0 : covered, clearBottom = atBottom ? covered : 0;
  if (top < offset + clearTop || bottom > offset + view - clearBottom) {
    const most = Math.max(0, textarea.scrollHeight - view);
    textarea.scrollTop = Math.min(Math.max(top - view / 3, 0), most);
    // The layer follows at once, so what is measured next is where the text now is.
    editor.layer.scrollTop = textarea.scrollTop;
    offset = textarea.scrollTop;
  }
  if (!bar) return;

  // The match's columns: from its start to its end on one row, the whole row when it wraps onto another.
  const oneRow = rects.every(rect => Math.abs(rect.top - rects[0].top) < 1);
  const last = rects[rects.length - 1], box = bar.getBoundingClientRect();
  const left = oneRow ? rects[0].left : -Infinity, right = oneRow ? last.left + last.width : Infinity;
  if (right < box.left || left > box.right) return;
  const underTop = top < offset + covered, underBottom = bottom > offset + view - covered;
  if (atBottom ? underBottom && !underTop : underTop && !underBottom) {
    if (atBottom) bar.removeAttribute("data-pmd-at");
    else bar.setAttribute("data-pmd-at", "bottom");
  }
}

export function undo(root) {
  const editor = editors.get(root);
  return !!editor && history(editor, "undo");
}

export function redo(root) {
  const editor = editors.get(root);
  return !!editor && history(editor, "redo");
}

// Applies a format to the selection, as its shortcut does. `format` is a name of MarkdownFormat.
export function command(root, format) {
  const editor = editors.get(root);
  if (editor) act(editor, { command: "format", argument: format });
}

// Makes the selected lines headings one level deeper, as the toolbar's heading button does.
export function cycleHeading(root) {
  const editor = editors.get(root);
  if (editor) act(editor, { command: "cycleHeading" });
}

// Aligns the pipe table the caret is in, as Tab in it does.
export function formatTable(root) {
  const editor = editors.get(root);
  if (editor) act(editor, { command: "formatTable" });
}

// Sets up a toolbar the component rendered: its tooltips written for the platform, and undo and redo for the history.
export function refreshToolbar(root) {
  const editor = editors.get(root);
  if (!editor) return;
  if (isMac) {
    for (const button of root.querySelectorAll(".pmd-editor-toolbar > button[data-pmd-title-mac]")) {
      button.title = button.getAttribute("data-pmd-title-mac");
    }
  }
  updateHistoryButtons(editor);
  // The toolbar comes and goes with ShowToolbar, so its size is watched once it is there.
  const toolbar = root.querySelector(".pmd-editor-toolbar");
  if (toolbar && toolbar !== editor.watchedToolbar) {
    editor.watchedToolbar = toolbar;
    editor.resize.observe(toolbar);
  }
  layoutToolbar(editor);
}

// Keeps the toolbar on one row (polhem-dev/polhem-markdown#166): the buttons that do not fit are left out, in order from
// the end, and the button at the end of the row opens a menu of them, as in the Avalonia editor. A separator left last on
// the row is left out too. The tab stop moves to that button when its own button is left out.
function layoutToolbar(editor) {
  const toolbar = editor.root.querySelector(".pmd-editor-toolbar"), more = toolbar?.querySelector(".pmd-editor-more");
  if (!more) return;
  const items = [...toolbar.children].filter(child => child !== more && child.tagName !== "DIV");
  for (const item of items) item.removeAttribute("data-pmd-overflow");
  more.hidden = true;
  const style = getComputedStyle(toolbar), limit = toolbar.clientWidth - (Number.parseFloat(style.paddingRight) || 0);
  const last = items[items.length - 1];
  if (last && last.offsetLeft + last.offsetWidth > limit) {
    more.hidden = false;
    const room = limit - more.offsetWidth - (Number.parseFloat(style.columnGap) || 0);
    let fit = 0;
    while (fit < items.length && items[fit].offsetLeft + items[fit].offsetWidth <= room) fit++;
    while (fit > 0 && items[fit - 1].tagName !== "BUTTON") fit--;
    for (const item of items.slice(fit)) item.setAttribute("data-pmd-overflow", "");
  }
  const stop = items.find(item => item.tabIndex === 0);
  if (more.hidden && more.tabIndex === 0) {
    more.tabIndex = -1;
    const first = items.find(item => item.tagName === "BUTTON");
    if (first) first.tabIndex = 0;
  } else if (!more.hidden && stop?.hasAttribute("data-pmd-overflow")) {
    stop.tabIndex = -1;
    more.tabIndex = 0;
  }
  // A menu laid out for another width would list the wrong buttons.
  closeMenu(editor, false);
}

// The menu of the buttons left out of the toolbar's row: an entry for each, with its icon and label, in their order.
function openMenu(editor, focusFirst) {
  const toolbar = editor.root.querySelector(".pmd-editor-toolbar"), more = toolbar?.querySelector(".pmd-editor-more");
  const menu = toolbar?.querySelector(".pmd-editor-menu");
  if (!more || !menu) return;
  const entries = [];
  for (const source of toolbar.querySelectorAll(":scope > button[data-pmd-overflow]")) {
    const entry = document.createElement("button");
    entry.type = "button";
    entry.className = "pmd-editor-menu-item";
    entry.tabIndex = -1;
    entry.disabled = source.disabled;
    entry.setAttribute("role", "menuitem");
    entry.setAttribute("data-pmd-item", source.getAttribute("data-pmd-item"));
    const icon = source.querySelector("svg")?.cloneNode(true), label = document.createElement("span");
    label.textContent = source.getAttribute("aria-label");
    if (icon) entry.append(icon);
    entry.append(label);
    entries.push(entry);
  }
  menu.replaceChildren(...entries);
  menu.hidden = false;
  more.setAttribute("aria-expanded", "true");
  // Under the button, its right edge on the button's.
  menu.style.left = Math.max(0, more.offsetLeft + more.offsetWidth - menu.offsetWidth) + "px";
  editor.menuOutside = e => {
    if (!menu.contains(e.target) && !more.contains(e.target)) closeMenu(editor, false);
  };
  document.addEventListener("mousedown", editor.menuOutside, true);
  if (focusFirst) entries.find(entry => !entry.disabled)?.focus();
}

function closeMenu(editor, focusMore) {
  if (!editor.menuOutside) return;
  document.removeEventListener("mousedown", editor.menuOutside, true);
  editor.menuOutside = null;
  const toolbar = editor.root.querySelector(".pmd-editor-toolbar"), more = toolbar?.querySelector(".pmd-editor-more");
  const menu = toolbar?.querySelector(".pmd-editor-menu");
  if (menu) {
    menu.hidden = true;
    menu.replaceChildren();
  }
  more?.setAttribute("aria-expanded", "false");
  if (focusMore) more?.focus();
}

// The entry of the toolbar's menu an event happened on, if any.
function menuEntry(e) {
  return e.target?.closest?.(".pmd-editor-menu > button") ?? null;
}

// The keys of the toolbar's menu: the arrow keys, Home and End move between its entries, Escape closes it and goes back
// to its button, and Tab closes it. Enter and Space press an entry, as on any button.
function onMenuKey(editor, e) {
  if (e.key === "Escape") {
    e.preventDefault();
    closeMenu(editor, true);
    return;
  }
  if (e.key === "Tab") {
    closeMenu(editor, false);
    return;
  }
  const entries = [...e.target.closest(".pmd-editor-menu").children].filter(entry => !entry.disabled);
  const current = entries.indexOf(e.target.closest("button"));
  const next = { ArrowUp: (current + entries.length - 1) % entries.length, ArrowDown: (current + 1) % entries.length,
    Home: 0, End: entries.length - 1 }[e.key];
  if (next === undefined || !entries.length) return;
  e.preventDefault();
  entries[next].focus();
}

// The toolbar button an event happened on, if any.
function toolbarButton(e) {
  return e.target?.closest?.(".pmd-editor-toolbar > button") ?? null;
}

function onToolbarButton(editor, button) {
  const item = button.getAttribute("data-pmd-item");
  if (item === "Undo" || item === "Redo") history(editor, item === "Undo" ? "undo" : "redo");
  else if (item === "Heading") act(editor, { command: "cycleHeading" });
  else act(editor, { command: "format", argument: item });
  // A click with the keyboard leaves the focus on the button; the text is where the result is.
  editor.textarea.focus({ preventScroll: true });
}

// Moves between the toolbar's buttons with the arrow keys, Home and End, and back to the text with Escape. Tab reaches
// the toolbar once, on the button last moved to.
function onToolbarKey(editor, e) {
  if (e.key === "Escape") {
    e.preventDefault();
    editor.textarea.focus({ preventScroll: true });
    return;
  }
  const buttons = [...editor.root.querySelectorAll(".pmd-editor-toolbar > button")]
    .filter(button => !button.disabled && !button.hidden && !button.hasAttribute("data-pmd-overflow"));
  const current = buttons.indexOf(e.target.closest("button"));
  if (current < 0) return;
  const next = { ArrowLeft: (current + buttons.length - 1) % buttons.length, ArrowRight: (current + 1) % buttons.length,
    Home: 0, End: buttons.length - 1 }[e.key];
  if (next === undefined) return;
  e.preventDefault();
  for (const button of buttons) button.tabIndex = -1;
  buttons[next].tabIndex = 0;
  buttons[next].focus();
}

// Enables undo and redo when there is a step to take and the editor is not read-only.
function updateHistoryButtons(editor) {
  const root = editor.root, readOnly = editor.textarea.readOnly;
  const undo = root.querySelector(".pmd-editor-toolbar > button[data-pmd-item=Undo]");
  const redo = root.querySelector(".pmd-editor-toolbar > button[data-pmd-item=Redo]");
  if (undo) undo.disabled = readOnly || editor.undo.length === 0;
  if (redo) redo.disabled = readOnly || editor.redo.length === 0;
}

// Takes the spans of a scan of the text as it was after edit `version`, as a patch on those sent before (the format is
// described in SyntaxSpanPatch.cs). The spans are then moved by the edits made since.
export function applySpans(root, version, bytes) {
  const editor = editors.get(root);
  if (!editor) return;
  const numbers = new Int32Array(bytes.slice().buffer);
  const [at, removed, delta] = numbers;
  const inserted = [];
  for (let index = 3; index < numbers.length; index += 3) inserted.push([numbers[index], numbers[index + 1], numbers[index + 2]]);
  const base = editor.base;
  for (let index = at + removed; index < base.length; index++) base[index] = [base[index][0] + delta, base[index][1], base[index][2]];
  base.splice(at, removed, ...inserted);

  editor.pending = editor.pending.filter(edit => edit.version > version);
  const spans = base.map(span => span.slice());
  for (const edit of editor.pending) shift(spans, edit);
  editor.spans = spans;
  render(editor);
}

function count(text, character, end) {
  let found = 0;
  for (let at = text.indexOf(character); at >= 0 && at < end; at = text.indexOf(character, at + 1)) found++;
  return found;
}

// The top and height of a line of the layer, in the coordinates the textarea scrolls in.
function lineBox(editor, line) {
  const box = line.getBoundingClientRect(), layer = editor.layer.getBoundingClientRect();
  return { top: box.top - layer.top + editor.layer.scrollTop, height: box.height };
}

function paddingTop(editor) {
  return Number.parseFloat(getComputedStyle(editor.textarea).paddingTop) || 0;
}

// The offset of the text at the top of the editor: the line there, as far into it as the top is down a wrapped line.
function firstVisible(editor) {
  const lines = editor.layer.children, top = editor.textarea.scrollTop + paddingTop(editor);
  let low = 0, high = lines.length - 1;
  while (low < high) {
    const middle = (low + high + 1) >> 1;
    if (lineBox(editor, lines[middle]).top <= top) low = middle;
    else high = middle - 1;
  }
  const text = editor.local;
  let lineStart = 0;
  for (let index = 0; index < low; index++) lineStart = text.indexOf("\n", lineStart) + 1;
  const lineEnd = text.indexOf("\n", lineStart), length = (lineEnd < 0 ? text.length : lineEnd) - lineStart;
  const box = lineBox(editor, lines[low]);
  const fraction = box.height > 0 ? Math.min(Math.max((top - box.top) / box.height, 0), 1) : 0;
  return lineStart + Math.round(fraction * length);
}

function scheduleReport(editor) {
  if (!editor.reportScroll || editor.frame) return;
  editor.frame = requestAnimationFrame(() => {
    editor.frame = 0;
    if (!editors.has(editor.root)) return;
    const offset = firstVisible(editor);
    if (offset === editor.firstVisible) return;
    editor.firstVisible = offset;
    editor.component.invokeMethodAsync("FirstVisibleChanged", offset).catch(() => { /* The component is gone. */ });
  });
}

// Tells the component where the selection is, once a frame at most, when it moved since the last report.
function scheduleSelectionReport(editor) {
  if (editor.selectionFrame) return;
  editor.selectionFrame = requestAnimationFrame(() => {
    editor.selectionFrame = 0;
    if (!editors.has(editor.root)) return;
    const [start, end] = selection(editor.textarea), reported = editor.reportedSelection;
    // Whether the caret is at the start of the selection, as after selecting backwards, for MarkdownEditor.CaretOffset.
    const backward = start < end && editor.textarea.selectionDirection === "backward";
    if (start === reported[0] && end === reported[1] && backward === editor.reportedBackward) return;
    editor.reportedSelection = [start, end];
    editor.reportedBackward = backward;
    editor.component.invokeMethodAsync("SelectionChanged", start, end, backward).catch(() => { /* The component is gone. */ });
  });
}

// Tells the component, once a frame at most, that the text may have moved on the screen, while it asks to hear.
function scheduleViewReport(editor) {
  if (!editor.reportView || editor.viewFrame) return;
  editor.viewFrame = requestAnimationFrame(() => {
    editor.viewFrame = 0;
    if (!editors.has(editor.root) || !editor.reportView) return;
    editor.component.invokeMethodAsync("ViewChanged").catch(() => { /* The component is gone. */ });
  });
}

// Scrolls the line holding `offset` into view, if it is not.
function reveal(editor, offset) {
  const line = editor.layer.children[count(editor.local, "\n", offset)];
  if (!line) return;
  const textarea = editor.textarea, padding = paddingTop(editor), { top, height } = lineBox(editor, line);
  if (top < textarea.scrollTop + padding) textarea.scrollTop = top - padding;
  else if (top + height > textarea.scrollTop + textarea.clientHeight - padding) {
    textarea.scrollTop = top + height - textarea.clientHeight + padding;
  }
}

// The selection, as the answer to a change the component asked for, which tells it of the selection itself.
function answer(editor) {
  editor.reportedSelection = selection(editor.textarea);
  return editor.reportedSelection;
}

// Runs `run` now, or once a command waiting for its answer is done, as what the user types meanwhile is.
function whenIdle(editor, run) {
  if (!editor.busy) return run();
  return new Promise(done => editor.queue.push({ run, done }));
}

// The edits made after edit `version`, which the component has not heard of when it asks for something in its text.
function editsSince(editor, version) {
  // NOTE: `pending` holds every edit past the last scan, and the component's version is at least the scan's.
  return editor.pending.filter(edit => edit.version > version);
}

// Moves `changes` in the text after edit `version` past the edits made since, or null when one of those changed a range.
// A range that ends where an edit starts comes before it, and one that starts where an edit ends comes after it.
function mapChanges(editor, version, changes) {
  const edits = editsSince(editor, version), mapped = [];
  for (const [start, end, text] of changes) {
    let from = start, to = end;
    for (const edit of edits) {
      const editEnd = edit.start + edit.removed, delta = edit.text.length - edit.removed;
      if (to <= edit.start) continue;
      if (from >= editEnd) { from += delta; to += delta; continue; }
      return null;
    }
    mapped.push([from, to, text]);
  }
  return mapped;
}

// Moves a range { start, end } with an edit as AvaloniaEdit moves the segments of the Avalonia editor's marks, so marks
// behave the same in both editors. Text inserted inside the range is part of it, and text inserted where it starts or
// ends is not; a replacement that begins in the range and runs past it cuts the range there. The C# side moves its marks
// by the same rule, in MarkdownRangeMark.Move; both must agree.
function moveRange(range, edit) {
  const at = edit.start, removed = edit.removed, inserted = edit.text.length, delta = inserted - removed;
  if (removed === 0) {
    if (range.start < at && at < range.end) range.end += inserted;
    else if (range.start >= at) { range.start += inserted; range.end += inserted; }
    return;
  }
  if (range.end < at) return;
  if (range.start > at + removed) {
    range.start += delta;
    range.end += delta;
  } else if (range.start <= at) {
    range.end = range.end >= at + removed ? range.end + delta : at;
  } else {
    const rest = Math.max(0, range.end - (at + removed));
    range.start = at + inserted;
    range.end = range.start + rest;
  }
}

// Where `point` lands after an edit, for the caret: text inserted at it goes before it, and a point inside the removed
// text goes after the text that replaces it.
function follow(point, edit) {
  const at = edit.start, removed = edit.removed.length, inserted = edit.inserted.length;
  if (point < at || (point === at && removed > 0)) return point;
  return point <= at + removed ? at + inserted : point + inserted - removed;
}

// Makes `changes`, each [start, end, text] in the text as it is, ordered and apart, as one step to undo of `kind`. The
// selection follows them as it does typing, and the component hears of them as one change.
function applyChanges(editor, changes, kind) {
  const textarea = editor.textarea, before = selection(textarea);
  let [start, end] = before;
  const edits = [];
  for (let index = changes.length - 1; index >= 0; index--) {
    const [from, to, text] = changes[index];
    const edit = { start: from, removed: editor.local.slice(from, to), inserted: text };
    textarea.setRangeText(text, from, to, "preserve");
    commit(editor, edit);
    start = follow(start, edit);
    end = follow(end, edit);
    edits.push(edit);
  }
  send(editor);
  textarea.setSelectionRange(start, end);
  return record(editor, edits, kind, before, [start, end]);
}

// Where a pending preview is: the original range from `os` to `ps`, followed by the proposed text from `ps`, `pl` long.
// These follow PreviewSpan.cs of the Avalonia editor.

// Whether removing `removed` characters at `offset` would change the proposed text. Text inserted where it starts or ends
// is outside it.
function touchesProposed(span, offset, removed) {
  return span.pl > 0 && offset + removed > span.ps && offset < span.ps + span.pl;
}

// Follows an edit that leaves the proposed text alone, and answers where it is in the text without the proposed text.
function followSpan(span, offset, removed, inserted) {
  const mapped = span.pl > 0 && offset >= span.ps + span.pl ? offset - span.pl : offset;
  const start = movePoint(span.os, offset, removed, inserted);
  span.ps = movePoint(span.ps, offset, removed, inserted);
  span.os = Math.min(start, span.ps);
  return mapped;
}

function movePoint(point, offset, removed, inserted) {
  if (point < offset || (point === offset && removed > 0)) return point;
  return point <= offset + removed ? offset + inserted : point + inserted - removed;
}

// Where `offset` lands once the proposed text of `span` is gone.
function withoutProposed(offset, span) {
  if (offset <= span.ps) return offset;
  return offset < span.ps + span.pl ? span.ps : offset - span.pl;
}

// Whether the input `e` is about to change the proposed text of the pending preview, which the user may not edit.
function changesProposed(editor, e) {
  const preview = editor.preview;
  if (!preview?.applied || !preview.span.pl) return false;
  const { ps, pl } = preview.span, pe = ps + pl, [start, end] = selection(editor.textarea);
  if (start < end) return start < pe && end > ps;
  if (e.inputType.endsWith("Backward")) return start > ps && start <= pe;
  if (e.inputType.endsWith("Forward")) return start >= ps && start < pe;
  return start > ps && start < pe;
}

// Follows an edit with the pending preview. An edit from code that changes the proposed text ends the preview and leaves
// the text as it is; an undo or a redo only replays an edit the preview already followed.
function followPreview(editor, edit, replaying) {
  const preview = editor.preview;
  if (!preview?.applied) return;
  if (!replaying && touchesProposed(preview.span, edit.start, edit.removed)) {
    endPreview(editor);
    return;
  }
  followSpan(preview.span, edit.start, edit.removed, edit.text.length);
  reportPreview(editor);
}

function endPreview(editor) {
  const preview = editor.preview;
  if (!preview) return;
  preview.ended = true;
  editor.preview = null;
  reportPreview(editor, preview);
}

// Tells the component where the preview is and whether it is pending (0), undone (1) or over (2), when that changed.
function reportPreview(editor, preview = editor.preview) {
  if (!preview) return;
  const { os, ps, pl } = preview.span;
  let state = preview.applied ? 0 : 1;
  if (preview.ended) state = 2;
  const report = [preview.id, state, os, ps - os, pl], last = editor.reportedPreview;
  if (last && report.every((value, index) => value === last[index])) return;
  editor.reportedPreview = report;
  editor.component.invokeMethodAsync("PreviewChanged", ...report).catch(() => { /* The component is gone. */ });
}

// Removes the proposed text of `preview`, and on accepting replaces the original range with it as one step to undo. The
// steps since the preview started are rewritten for the text without the proposed text, and the preview's own step goes.
function resolve(editor, preview, accept) {
  const textarea = editor.textarea, undo = editor.undo, index = undo.findIndex(step => step.preview === preview);
  // NOTE: a step dropped off the start of a long history leaves only steps made since the preview started.
  const span = { ...preview.initial };
  for (const step of undo.slice(index + 1)) {
    step.selectionBefore = step.selectionBefore.map(offset => withoutProposed(offset, span));
    for (const edit of step.edits) edit.start = followSpan(span, edit.start, edit.removed.length, edit.inserted.length);
    step.selectionAfter = step.selectionAfter.map(offset => withoutProposed(offset, span));
  }
  if (index >= 0) undo.splice(index, 1);
  editor.redo.length = 0;

  const { os, ps, pl } = preview.span, pe = ps + pl;
  const before = selection(textarea).map(offset => withoutProposed(offset, preview.span));
  let [start, end] = before;
  preview.applied = false;
  endPreview(editor);
  if (accept) {
    const original = editor.local.slice(os, ps), length = preview.text.length;
    const edit = { start: os, removed: editor.local.slice(os, pe), inserted: preview.text };
    textarea.setRangeText(preview.text, os, pe, "preserve");
    commit(editor, edit, true);
    // Where an offset lands once the original range becomes the proposed text: after that text, if it was inside it.
    const after = offset => {
      if (offset <= os) return offset;
      return offset >= ps ? offset + length - original.length : os + length;
    };
    [start, end] = [after(start), after(end)];
    textarea.setSelectionRange(start, end);
    record(editor, [{ start: os, removed: original, inserted: preview.text }], "command", before, [start, end]);
  } else {
    textarea.setRangeText("", ps, pe, "preserve");
    commit(editor, { start: ps, removed: editor.local.slice(ps, pe), inserted: "" }, true);
    textarea.setSelectionRange(start, end);
  }
  send(editor);
  render(editor);
  updateHistoryButtons(editor);
  scheduleSelectionReport(editor);
}

// The boxes on the screen of the text from `start` to `end`, from the layer, which holds the same text as the textarea.
function rangeRects(editor, start, end) {
  const text = editor.local;
  start = Math.min(Math.max(start, 0), text.length);
  end = Math.min(Math.max(end, start), text.length);
  const from = position(editor, start), to = position(editor, end);
  if (!from || !to) return [];
  const range = document.createRange();
  range.setStart(from[0], from[1]);
  range.setEnd(to[0], to[1]);
  if (start === end) {
    const box = range.getBoundingClientRect();
    return [{ left: box.left, top: box.top, width: 0, height: box.height }];
  }
  return [...range.getClientRects()].filter(box => box.width > 0 || box.height > 0);
}

// The text node and the offset in it of `offset` in the text, in the layer's line that holds it.
function position(editor, offset) {
  const text = editor.local, line = editor.layer.children[count(text, "\n", offset)];
  if (!line) return null;
  let rest = offset - (text.lastIndexOf("\n", offset - 1) + 1);
  const walk = node => {
    for (const child of node.childNodes) {
      if (child.nodeType === 3) {
        if (rest <= child.data.length) return [child, rest];
        rest -= child.data.length;
      } else {
        const found = walk(child);
        if (found) return found;
      }
    }
    return null;
  };
  return walk(line);
}

function selection(textarea) {
  return [textarea.selectionStart, textarea.selectionEnd];
}

function difference(before, after) {
  const max = Math.min(before.length, after.length);
  // Compared by code point, so an edit next to an emoji does not start between the two halves of its surrogate pair.
  let head = 0;
  while (head < max && before.codePointAt(head) === after.codePointAt(head)) head++;
  let tail = 0;
  while (tail < max - head && before.codePointAt(before.length - 1 - tail) === after.codePointAt(after.length - 1 - tail)) tail++;
  return { start: head, removed: before.slice(head, before.length - tail), inserted: after.slice(head, after.length - tail) };
}

function onInput(editor, e) {
  const now = editor.textarea.value;
  if (now !== editor.local) {
    const edit = difference(editor.local, now);
    commit(editor, edit);
    if (!editor.composing && e?.type === "input") {
      record(editor, [edit], typing[e.inputType] ? "typing" : "other", editor.selectionBefore, selection(editor.textarea));
    }
  }
  if (!editor.composing) send(editor);
  scheduleSelectionReport(editor);
}

// What an input method composed is one step, from the text before it started to the text it left.
function endComposition(editor) {
  const start = editor.compositionStart;
  editor.compositionStart = null;
  if (start && start.text !== editor.local) {
    record(editor, [difference(start.text, editor.local)], "composition", start.selection, selection(editor.textarea));
  }
}

// Takes an edit already made in the textarea into the module's copy, its colors, its marks and the pending preview, and
// queues it for the component. `replaying` is set for an undo or a redo.
function commit(editor, edit, replaying = false) {
  editor.local = editor.textarea.value;
  const sent = { version: ++editor.version, start: edit.start, removed: edit.removed.length, text: edit.inserted };
  editor.pending.push(sent);
  editor.unsent.push(sent);
  shift(editor.spans, sent);
  if (editor.marks.length) {
    for (const mark of editor.marks) moveRange(mark, sent);
    editor.marks = editor.marks.filter(mark => mark.end > mark.start);
  }
  if (editor.find?.matches.length) {
    for (const match of editor.find.matches) moveRange(match, sent);
    editor.find.matches = editor.find.matches.filter(match => match.end > match.start);
  }
  followPreview(editor, sent, replaying);
  render(editor);
  scheduleViewReport(editor);
}

// Sends the edits not sent yet. The component tells the host of the last of them only, so edits made together, such as
// the changes of one replacement or of one undo, reach the host as one change.
function send(editor) {
  const last = editor.unsent.length - 1;
  for (const [index, edit] of editor.unsent.entries()) {
    for (let at = 0; at === 0 || at < edit.text.length; at += part) {
      const text = edit.text.slice(at, at + part), more = at + part < edit.text.length || index < last;
      editor.component.invokeMethodAsync("ApplyEdit", edit.version, edit.start + at, at === 0 ? edit.removed : 0, text, more)
        .catch(() => { /* The component is gone, or refused the edit; the next scan, if any, puts the colors right. */ });
    }
  }
  editor.unsent.length = 0;
}

// Moves spans with an edit: those after it move by the change in length, a span the edit falls inside grows or shrinks
// with it, and one the edit cuts through keeps the part outside it until the next scan.
function shift(spans, edit) {
  const delta = edit.text.length - edit.removed, end = edit.start + edit.removed;
  let write = 0;
  for (const span of spans) {
    const spanEnd = span[0] + span[1];
    if (spanEnd <= edit.start) { /* Before the edit. */ }
    else if (span[0] >= end) span[0] += delta;
    else if (span[0] <= edit.start && spanEnd >= end) span[1] += delta;
    else if (span[0] < edit.start) span[1] = edit.start - span[0];
    else { span[1] = spanEnd - end; span[0] = edit.start + edit.text.length; }
    if (span[1] > 0) spans[write++] = span;
  }
  spans.length = write;
}

// Makes an edit from code (a command, a replayed key, an undo or a redo), which the browser's own undo never sees. With
// a `kind`, the edit is recorded as a step to undo; with a `selection`, that is what is selected after it.
function apply(editor, start, end, text, kind = null, selection = null) {
  const textarea = editor.textarea, before = [textarea.selectionStart, textarea.selectionEnd];
  const edit = { start, removed: editor.local.slice(start, end), inserted: text };
  textarea.setRangeText(text, start, end, "end");
  commit(editor, edit);
  send(editor);
  if (selection) textarea.setSelectionRange(selection[0], selection[1]);
  if (kind) record(editor, [edit], kind, before, [textarea.selectionStart, textarea.selectionEnd]);
  scheduleSelectionReport(editor);
}

// Records `edits`, made in that order, as a step to undo, or adds them to the last step when they continue its typing.
// Answers the step.
function record(editor, edits, kind, selectionBefore, selectionAfter) {
  // A preview that was undone could come back with a redo, which a new step rules out.
  if (editor.preview && !editor.preview.applied) endPreview(editor);
  editor.redo.length = 0;
  const last = editor.undo[editor.undo.length - 1], time = Date.now(), edit = edits[0];
  if (kind === "typing" && last?.kind === "typing" && time - last.time < joinWithin && edits.length === 1
    && last.edits.length === 1 && !edit.inserted.includes("\n")) {
    const previous = last.edits[0];
    if (!edit.removed && !previous.removed && edit.start === previous.start + previous.inserted.length) {
      previous.inserted += edit.inserted;
      last.selectionAfter = selectionAfter;
      last.time = time;
      updateHistoryButtons(editor);
      return last;
    }
    if (!edit.inserted && !previous.inserted && edit.start + edit.removed.length === previous.start) {
      previous.start = edit.start;
      previous.removed = edit.removed + previous.removed;
      last.selectionAfter = selectionAfter;
      last.time = time;
      updateHistoryButtons(editor);
      return last;
    }
  }
  const step = { kind, edits, selectionBefore, selectionAfter, time };
  editor.undo.push(step);
  if (editor.undo.length > historyLimit) editor.undo.shift();
  updateHistoryButtons(editor);
  return step;
}

function history(editor, which) {
  const textarea = editor.textarea;
  if (textarea.readOnly || editor.composing) return false;
  if (editor.busy) {
    editor.queue.push({ history: which });
    return true;
  }
  const step = (which === "undo" ? editor.undo : editor.redo).pop();
  if (!step) return false;
  if (which === "undo") undoStep(editor, step);
  else redoStep(editor, step);
  send(editor);
  if (step.preview) reportPreview(editor, step.preview);
  updateHistoryButtons(editor);
  scheduleSelectionReport(editor);
  return true;
}

function undoStep(editor, step) {
  const preview = step.preview;
  // The preview stops being pending before its text goes, so it does not take the removal for a change to that text.
  if (preview && !preview.ended) preview.applied = false;
  for (const edit of [...step.edits].reverse()) replay(editor, edit.start, edit.start + edit.inserted.length, edit.removed);
  editor.textarea.setSelectionRange(step.selectionBefore[0], step.selectionBefore[1]);
  editor.redo.push(step);
}

function redoStep(editor, step) {
  const preview = step.preview;
  for (const edit of step.edits) replay(editor, edit.start, edit.start + edit.removed.length, edit.inserted);
  editor.textarea.setSelectionRange(step.selectionAfter[0], step.selectionAfter[1]);
  step.time = 0;
  editor.undo.push(step);
  if (preview && !preview.ended) {
    preview.applied = true;
    preview.span = { ...preview.initial };
    render(editor);
  }
}

// Makes an edit of an undo or a redo, which the step already holds.
function replay(editor, start, end, text) {
  editor.textarea.setRangeText(text, start, end, "end");
  commit(editor, { start, removed: editor.local.slice(start, end), inserted: text }, true);
}

function onBeforeInput(editor, e) {
  if (e.inputType === "historyUndo" || e.inputType === "historyRedo") {
    // Undo and redo from the browser's Edit menu.
    if (e.cancelable) {
      e.preventDefault();
      history(editor, e.inputType === "historyUndo" ? "undo" : "redo");
    }
    return;
  }
  if (e.cancelable && changesProposed(editor, e)) {
    // The proposed text of a pending preview is the host's, until it is accepted.
    e.preventDefault();
    return;
  }
  if (e.cancelable && wrapsSelection(editor, e)) {
    // The component works out the wrapping, as a command; until it answers, what is typed waits behind it.
    e.preventDefault();
    act(editor, { command: "wrap", argument: e.data, fallback: e.data });
    return;
  }
  if (editor.busy && !editor.replaying && e.cancelable && !e.isComposing && replayable[e.inputType]) {
    // NOTE: typing on while a command waits would put the keys before the command's edit on a slow connection, so
    // they are held back and replayed after it.
    e.preventDefault();
    const data = e.inputType === "insertFromPaste" ? e.dataTransfer?.getData("text/plain") : e.data;
    editor.queue.push({ input: e.inputType, data });
    return;
  }
  if (!editor.composing) editor.selectionBefore = selection(editor.textarea);
}

// Whether the input `e` types a Markdown marker over a selection, which wraps it instead of replacing it. Text an input
// method composes never does, nor does a character typed with nothing selected, which gets no closing marker either.
function wrapsSelection(editor, e) {
  const { selectionStart: start, selectionEnd: end } = editor.textarea;
  return e.inputType === "insertText" && !e.isComposing && !editor.composing && start < end
    && typeof e.data === "string" && e.data.length === 1 && wrapMarkers.includes(e.data);
}

// The text the copy and cut keys and commands take: the selection, or with nothing selected the caret's whole line with
// its line break, as AvaloniaEdit's keys take in the Avalonia editor.
function copiedRange(editor) {
  const { selectionStart: start, selectionEnd: end } = editor.textarea, text = editor.local;
  if (start < end) return [start, end];
  const lineStart = text.lastIndexOf("\n", start - 1) + 1, lineEnd = text.indexOf("\n", start);
  return [lineStart, lineEnd < 0 ? text.length : lineEnd + 1];
}

// Copying or cutting with nothing selected takes the caret's whole line, which the browser would not copy at all. A
// selection is left to the browser.
function onCopy(editor, e, cut) {
  const textarea = editor.textarea;
  if (textarea.selectionStart !== textarea.selectionEnd || editor.composing || !e.clipboardData) return;
  const [from, to] = copiedRange(editor);
  if (from === to) return;
  e.preventDefault();
  e.clipboardData.setData("text/plain", editor.local.slice(from, to));
  if (cut) removeCut(editor, from, to);
}

// Removes what a cut took, as one step to undo, unless the editor is read-only or it is the proposed text of a pending
// preview, which only the host changes.
function removeCut(editor, from, to) {
  const preview = editor.preview;
  if (editor.textarea.readOnly || (preview?.applied && touchesProposed(preview.span, from, to - from))) return false;
  whenIdle(editor, () => apply(editor, from, to, "", "other"));
  return true;
}

// Puts what a copy takes on the clipboard, for MarkdownEditor.CopyAsync and CutAsync, and with `cut` removes it. The
// answer is whether the clipboard took it: the browser refuses a page that is not in a secure context or not in front.
export async function copy(root, cut) {
  const editor = editors.get(root);
  if (!editor || (cut && editor.textarea.readOnly)) return false;
  const [from, to] = copiedRange(editor), version = editor.version;
  if (from === to) return false;
  try {
    await navigator.clipboard.writeText(editor.local.slice(from, to));
  } catch {
    return false;
  }
  // NOTE: the text is removed only if it did not change while the clipboard took it.
  if (cut && (editor.version !== version || !removeCut(editor, from, to))) return false;
  return true;
}

// Pastes the clipboard's text over the selection, as the paste key does, for MarkdownEditor.PasteAsync. The answer is
// whether there was text to paste: the browser asks the user, or refuses, before a page reads the clipboard.
export async function paste(root) {
  const editor = editors.get(root);
  if (!editor || editor.textarea.readOnly) return false;
  let data;
  try {
    data = await navigator.clipboard.readText();
  } catch {
    return false;
  }
  if (!data || editor.textarea.readOnly || editor.composing || changesProposed(editor, { inputType: "insertFromPaste" })) return false;
  const textarea = editor.textarea, { selectionStart: start, selectionEnd: end } = textarea;
  const text = data.replace(/\r\n?/g, "\n");
  if (start < end && !editor.local.slice(start, end).includes("\n") && data.length <= addressLimit && maybeAddress.test(data.trim())) {
    act(editor, { command: "pasteLink", argument: data, fallback: text });
  } else if (editor.busy) {
    editor.queue.push({ input: "insertFromPaste", data: text });
  } else {
    apply(editor, start, end, text, "other");
  }
  return true;
}

// Selects the whole text, for MarkdownEditor.SelectAllAsync. The answer is the selection.
export function selectAll(root) {
  const editor = editors.get(root);
  if (!editor) return null;
  editor.textarea.setSelectionRange(0, editor.local.length);
  editor.reportedBackward = false;
  return answer(editor);
}

// Pasting an address over a selection on one line asks the component to make the selection a link to it; other text, and
// an address the component refuses, is pasted as usual. A paste over the proposed text of a pending preview is left to
// `beforeinput`, which refuses it.
function onPaste(editor, e) {
  const textarea = editor.textarea, { selectionStart: start, selectionEnd: end } = textarea;
  if (textarea.readOnly || editor.composing || start === end || editor.local.slice(start, end).includes("\n")) return;
  const data = e.clipboardData?.getData("text/plain");
  if (!data || data.length > addressLimit || !maybeAddress.test(data.trim())) return;
  if (changesProposed(editor, { inputType: "insertFromPaste" })) return;
  e.preventDefault();
  act(editor, { command: "pasteLink", argument: data, fallback: data.replace(/\r\n?/g, "\n") });
}

// What a key does in the editor, or null for what the browser does with it.
function keyAction(e) {
  const command = isMac ? e.metaKey : e.ctrlKey, key = e.key.toLowerCase();
  if (command && key === "z") return { history: e.shiftKey ? "redo" : "undo" };
  if (!isMac && e.ctrlKey && !e.shiftKey && key === "y") return { history: "redo" };
  if (command && !e.shiftKey && shortcuts[key]) return { command: "format", argument: shortcuts[key] };
  if (e.ctrlKey || e.metaKey) return null;
  if (e.key === "Enter" && !e.shiftKey) return { key: "Enter" };
  if (e.key === "Tab") return { key: "Tab", outdent: e.shiftKey };
  return null;
}

// The command of a key that expands or shrinks the selection along the structure of the text, or null for another key.
// The keys are VS Code's and the Avalonia editor's: Ctrl+Shift+Cmd with an arrow on a Mac, where Shift+Option with an
// arrow selects by word, and Shift+Alt with an arrow elsewhere.
function scopeKey(e) {
  if (e.key !== "ArrowRight" && e.key !== "ArrowLeft") return null;
  const chord = isMac
    ? e.ctrlKey && e.shiftKey && e.metaKey && !e.altKey
    : e.shiftKey && e.altKey && !e.ctrlKey && !e.metaKey;
  if (!chord) return null;
  return e.key === "ArrowRight" ? "expandSelection" : "shrinkSelection";
}

// Whether the caret is on a list item, past its marker, with nothing selected across lines.
function onListItem(editor) {
  const { selectionStart: start, selectionEnd: end } = editor.textarea, text = editor.local;
  const lineStart = text.lastIndexOf("\n", start - 1) + 1;
  return !text.slice(start, end).includes("\n") && listItem.test(text.slice(lineStart, start));
}

// Whether the caret is in a pipe table, with nothing selected across lines: on a line with a bar, in a run of such lines
// where a header row, at or above the caret's line, is followed by a delimiter row, and not in a fenced code block. It
// follows MarkdownFormatter.MoveTableCell, which has the last word, closely enough to know whether to take Tab.
function inTable(editor) {
  const { selectionStart: start, selectionEnd: end } = editor.textarea, text = editor.local;
  if (text.slice(start, end).includes("\n")) return false;
  const lines = text.split("\n"), caret = count(text, "\n", start);
  const isRow = line => line.trim() !== "" && tableBar.test(line);
  if (!isRow(lines[caret])) return false;
  let index = caret;
  while (index > 0 && isRow(lines[index - 1])) index--;
  for (; index < caret + 1 && index + 1 < lines.length && isRow(lines[index + 1]); index++) {
    if (!isDelimiterRow(lines[index]) && isDelimiterRow(lines[index + 1])) return !inFencedCode(lines, index);
  }
  return false;
}

function isDelimiterRow(line) {
  const cells = line.trim().replace(/^\|/, "").replace(/\|$/, "").split("|");
  return line.includes("|") && cells.every(cell => delimiterCell.test(cell));
}

// Whether the line at `end` is inside a fenced code block.
function inFencedCode(lines, end) {
  let fence = "";
  for (let index = 0; index < end; index++) {
    const match = fenceOpening.exec(lines[index]);
    if (!match) continue;
    const run = match[1];
    if (!fence) fence = run;
    else if (run[0] === fence[0] && run.length >= fence.length && !lines[index].slice(match[0].length).trim()) fence = "";
  }
  return fence !== "";
}

function onKeyDown(editor, e) {
  if (e.isComposing || editor.composing) return;
  const find = editor.findKeys ? findKeyAction(editor, e) : null;
  if (find) {
    e.preventDefault();
    askFind(editor, find);
    return;
  }
  const scope = scopeKey(e);
  if (scope) {
    // It only selects, so it works when the editor is read-only too.
    e.preventDefault();
    if (editor.busy) editor.queue.push({ scope });
    else run(editor, scope, null, null);
    return;
  }
  if (e.altKey) return;
  const action = keyAction(e);
  if (!action) return;
  if (action.history) {
    e.preventDefault();
    history(editor, action.history);
  } else if (editor.textarea.readOnly) {
    // A read-only editor takes no command; Enter and Tab do what they do anywhere.
  } else if (editor.busy) {
    e.preventDefault();
    editor.queue.push(action);
  } else if (action.command || onListItem(editor) || (action.key === "Tab" && inTable(editor))) {
    // NOTE: Tab is taken only on a list item or in a table. Elsewhere it moves the focus on, so a keyboard user can leave
    // the editor.
    e.preventDefault();
    act(editor, action);
  }
}

// Carries out a key or a command: Enter and Tab become commands on a list item, Tab in a table too, and they type as
// usual elsewhere. A command with a `fallback` types it when the component has no edit for it.
function act(editor, action) {
  if (editor.textarea.readOnly) return;
  if (editor.busy) {
    editor.queue.push(action);
    return;
  }
  const { selectionStart: start, selectionEnd: end } = editor.textarea;
  if (action.command) run(editor, action.command, action.argument, action.fallback ?? null);
  else if (action.key === "Enter") onListItem(editor) ? run(editor, "continueList", null, "\n") : apply(editor, start, end, "\n", "other");
  else if (action.key === "Tab" && onListItem(editor)) run(editor, action.outdent ? "outdent" : "indent", null, null);
  else if (action.key === "Tab" && inTable(editor)) run(editor, action.outdent ? "previousCell" : "nextCell", null, null);
}

// Asks the component for the edit of a command and applies it as one step to undo; `fallback` is typed when there is
// no edit. Until the answer comes, what the user types is queued.
function run(editor, command, argument, fallback) {
  const textarea = editor.textarea, start = textarea.selectionStart, length = textarea.selectionEnd - start;
  const version = editor.version, generation = editor.generation;
  editor.busy = true;
  const done = answer => {
    editor.busy = false;
    editor.replaying = true;
    try {
      // An answer for a text the host has since replaced is dropped, with the keys queued for it.
      if (generation === editor.generation && version === editor.version) {
        if (answer) {
          const [at, removed, text, selectionStart, selectionLength] = answer;
          if (removed || text) apply(editor, at, at + removed, text, "command", [selectionStart, selectionStart + selectionLength]);
          else {
            // An edit that changes no text, such as Tab in a table already aligned, only selects, with nothing to undo.
            textarea.setSelectionRange(selectionStart, selectionStart + selectionLength);
            if (selectionCommands.has(command)) reveal(editor, selectionStart + selectionLength);
            scheduleSelectionReport(editor);
          }
        } else if (fallback) {
          apply(editor, textarea.selectionStart, textarea.selectionEnd, fallback, "other");
        }
      }
      replayQueue(editor);
    } finally {
      editor.replaying = false;
    }
  };
  editor.component.invokeMethodAsync("Command", command, version, start, length, argument).then(done, () => done(null));
}

function replayQueue(editor) {
  while (editor.queue.length && !editor.busy) {
    const item = editor.queue.shift(), { selectionStart: start, selectionEnd: end } = editor.textarea;
    if (item.run) item.done(item.run());
    else if (item.history) history(editor, item.history);
    else if (item.scope) run(editor, item.scope, null, null);
    else if (item.command || item.key) act(editor, item);
    else replayInput(editor, item, start, end);
  }
}

// Types a key held back while a command waited, over the selection from `start` to `end`.
function replayInput(editor, item, start, end) {
  if (item.input === "deleteContentBackward") {
    if (start < end) apply(editor, start, end, "", "typing");
    else if (start > 0) apply(editor, start - 1, start, "", "typing");
  } else if (item.input === "deleteContentForward") {
    apply(editor, start, start < end ? end : Math.min(end + 1, editor.local.length), "", "typing");
  } else if (item.input === "insertLineBreak" || item.input === "insertParagraph") {
    apply(editor, start, end, "\n", "other");
  } else if (item.data) {
    apply(editor, start, end, item.data, item.input === "insertFromPaste" ? "other" : "typing");
  }
}

const escapes = { "&": "&amp;", "<": "&lt;", ">": "&gt;" };
const escape = text => text.replace(/[&<>]/g, c => escapes[c]);

// The markup of each line, from the text, the spans and the marks. A span or a mark that crosses lines is cut at each line
// break, and a span is cut where a mark starts or ends.
function lineMarkup(editor) {
  const text = editor.local, spans = editor.spans, classes = editor.kindClasses, lines = [], bands = markBands(editor);
  let line = "", position = 0, index = 0, band = 0;
  // The markup of `from` to `to`, on one line: in a span of `names` unless it is null, and in the marks over it.
  const piece = (from, to, names) => {
    while (band < bands.length && bands[band].end <= from) band++;
    let markup = "";
    for (let at = from, next = band; at < to;) {
      const mark = bands[next];
      if (!mark || mark.start >= to) {
        markup += wrap(text.slice(at, to), names, null);
        break;
      }
      if (mark.start > at) {
        markup += wrap(text.slice(at, mark.start), names, null);
        at = mark.start;
        continue;
      }
      const end = Math.min(mark.end, to);
      markup += wrap(text.slice(at, end), names, mark.style);
      at = end;
      if (end === mark.end) next++;
    }
    return markup;
  };
  const plain = (from, to) => {
    for (let at = from; at < to;) {
      const lineEnd = text.indexOf("\n", at);
      if (lineEnd < 0 || lineEnd >= to) { line += piece(at, to, null); return; }
      lines.push(line + piece(at, lineEnd, null));
      line = "";
      at = lineEnd + 1;
    }
  };
  const styled = (from, to, code) => {
    const style = code >> 8, names = [classes[code & 255] || ""];
    if (style & 1) names.push("pmd-sx-bold");
    if (style & 2) names.push("pmd-sx-italic");
    if (style & 4) names.push("pmd-sx-strike");
    const className = names.join(" ").trim();
    for (let at = from; at < to;) {
      const lineEnd = text.indexOf("\n", at), end = lineEnd < 0 || lineEnd >= to ? to : lineEnd;
      if (end > at) line += piece(at, end, className);
      if (end === to) return;
      lines.push(line);
      line = "";
      at = end + 1;
    }
  };
  for (; index < spans.length; index++) {
    const [start, length, code] = spans[index];
    if (start < position) continue;
    if (start >= text.length) break;
    const end = Math.min(start + length, text.length);
    plain(position, start);
    styled(start, end, code);
    position = end;
  }
  plain(position, text.length);
  lines.push(line);
  return lines;
}

function wrap(text, names, style) {
  if (names === null && !style) return escape(text);
  return "<span" + (names === null ? "" : ' class="' + names + '"') + (style ? ' style="' + style + '"' : "") + ">"
    + escape(text) + "</span>";
}

// How each style of MarkdownRangeMarkStyle but Foreground draws: as a background image, so marks that overlap draw one
// over another. Foreground (3) colors the text instead.
const foregroundStyle = 3;
const markLayers = [
  color => "linear-gradient(" + color + "," + color + ")",
  color => "linear-gradient(" + color + "," + color + ") 0 100%/100% max(1px,.08em) no-repeat",
  color => "linear-gradient(" + color + "," + color + ") 0 55%/100% max(1px,.08em) no-repeat",
];

// The colors of a pending preview, which a host sets with these CSS variables. The backgrounds are translucent, so the
// text stays readable over any color, as in the Avalonia editor.
const removedColor = "var(--pmd-preview-removed,#e5484d)", addedColor = "var(--pmd-preview-added,#22a35a)";
const translucent = color => "color-mix(in srgb," + color + " 25%,transparent)";

// The colors of the matches of a find, the viewer's.
const findColor = "var(--pmd-find,rgba(255,213,0,.4))", findCurrentColor = "var(--pmd-find-current,rgba(255,150,50,.8))";

// The marks as runs of the text that are apart, each with the style of all the marks over it: those added later, and
// the preview's, drawn over the others, and the matches of a find under them all.
function markBands(editor) {
  const find = editor.find, marks = [];
  if (find) {
    for (const match of find.matches) {
      marks.push({ start: match.start, end: match.end, layer: markLayers[0](match === find.current ? findCurrentColor : findColor) });
    }
  }
  for (const mark of editor.marks) {
    marks.push(mark.style === foregroundStyle
      ? { start: mark.start, end: mark.end, color: mark.color }
      : { start: mark.start, end: mark.end, layer: markLayers[mark.style](mark.color) });
  }
  const preview = editor.preview;
  if (preview?.applied) {
    const { os, ps, pl } = preview.span;
    if (ps > os) {
      marks.push({ start: os, end: ps, layer: markLayers[2](removedColor) + "," + markLayers[0](translucent(removedColor)) });
    }
    if (pl) marks.push({ start: ps, end: ps + pl, layer: markLayers[0](translucent(addedColor)) });
  }
  if (!marks.length) return [];
  const points = [...new Set(marks.flatMap(mark => [mark.start, mark.end]))].sort((a, b) => a - b), bands = [];
  // NOTE: a sweep, rather than a look at every mark for every run, as a find can have thousands of matches. A mark is
  // over a run when it starts at or before the run and ends after the run's start, which is at or after its end.
  const byStart = marks.map((mark, index) => ({ ...mark, index })).sort((a, b) => a.start - b.start);
  let next = 0, active = [];
  for (let index = 0; index + 1 < points.length; index++) {
    const start = points[index], end = points[index + 1];
    active = active.filter(mark => mark.end > start);
    for (; next < byStart.length && byStart[next].start <= start; next++) {
      if (byStart[next].end > start) active.push(byStart[next]);
    }
    if (!active.length) continue;
    // The text takes the color of the Foreground mark added last, over its syntax color, which its class gives it.
    const over = [...active].sort((a, b) => b.index - a.index), layers = over.filter(mark => mark.layer).map(mark => mark.layer);
    const color = over.find(mark => mark.color)?.color;
    const style = [layers.length ? "background:" + layers.join(",") : "", color ? "color:" + color : ""].filter(Boolean).join(";");
    bands.push({ start, end, style: escapeAttribute(style) });
  }
  return bands;
}

const escapeAttribute = text => text.replaceAll("&", "&amp;").replaceAll('"', "&quot;");

// Draws the colored text, replacing only the lines whose markup changed, so typing in a long text stays quick.
function render(editor) {
  const lines = lineMarkup(editor), old = editor.lines, layer = editor.layer;
  let head = 0;
  while (head < lines.length && head < old.length && lines[head] === old[head]) head++;
  let tail = 0;
  while (tail < lines.length - head && tail < old.length - head
    && lines[lines.length - 1 - tail] === old[old.length - 1 - tail]) tail++;

  const removed = old.length - head - tail;
  for (let index = 0; index < removed; index++) layer.children[head].remove();
  const html = [];
  for (let index = head; index < lines.length - tail; index++) html.push("<span><span>" + lines[index] + "\n</span></span>");
  if (html.length) {
    const next = layer.children[head];
    next ? next.insertAdjacentHTML("beforebegin", html.join("")) : layer.insertAdjacentHTML("beforeend", html.join(""));
  }
  editor.lines = lines;

  // The gutter is as wide as the number of the last line, and at least two digits, so it does not grow at line 10.
  const digits = Math.max(2, String(lines.length).length);
  if (digits !== editor.digits) {
    editor.digits = digits;
    editor.root.style.setProperty("--pmd-gutter-digits", String(digits));
  }
  // NOTE: the scroll position is not copied here. Reading the textarea's makes the browser lay out the whole text at
  // once, which took about 40 ms a keystroke in a text of 130,000 characters; the scroll listener copies it instead.
}

// Tests of the parts of polhem-markdown-editor.js that let a host work on ranges of the text: the selection, changes
// from code, range marks and a previewed replacement. Run by `node --test tests/js`.
import { test, beforeEach, mock } from "node:test";
import assert from "node:assert/strict";
import { FakeRoot, FakeComponent, FakeResizeObserver, FakeMutationObserver, patchBytes } from "./fake-dom.mjs";

Object.defineProperty(globalThis, "navigator", { value: { platform: "Linux x86_64" }, configurable: true });
globalThis.ResizeObserver = FakeResizeObserver;
globalThis.MutationObserver = FakeMutationObserver;
const frames = [];
globalThis.requestAnimationFrame = callback => frames.push(callback);
globalThis.getComputedStyle = () => ({ paddingTop: "8px" });
const runFrames = () => { while (frames.length) frames.shift()(); };
const editor = await import("../../src/Polhem.Markdown.Blazor/wwwroot/polhem-markdown-editor.js");

const kinds = ["", "pmd-sx-marker"];
const Background = 0, Underline = 1, Strikethrough = 2, Foreground = 3;

beforeEach(() => {
  frames.length = 0;
  mock.method(Date, "now", () => 1_000_000);
});

function start(text) {
  const root = new FakeRoot(text), component = new FakeComponent();
  editor.init(root, component, text, kinds);
  root.textarea.setSelectionRange(0, 0);
  runFrames();
  component.calls.length = 0;
  return { root, component, textarea: root.textarea, layer: root.layer };
}

function calls(component, method) {
  return component.calls.filter(call => call.method === method).map(call => call.args);
}

// The marks drawn on the layer: each run of text with a style, and the style.
function marked(layer) {
  const runs = [];
  for (const line of layer.children) {
    for (const match of line.html.matchAll(/<span style="([^"]*)">([^<]*)<\/span>/g)) runs.push([match[2], match[1]]);
  }
  return runs;
}

test("a replacement is one step to undo, and the component hears of it as one change", async () => {
  const { root, textarea, component } = start("one two three");
  textarea.setSelectionRange(8, 13);

  const answer = await editor.replace(root, 0, [[0, 3, "1"], [4, 7, "2"]]);

  assert.equal(textarea.value, "1 2 three");
  assert.deepEqual(answer, [4, 9]);
  assert.deepEqual(calls(component, "ApplyEdit").map(args => args.slice(1)), [[4, 3, "2", true], [0, 3, "1", false]]);
  assert.equal(component.textFrom("one two three"), "1 2 three");

  assert.equal(editor.undo(root), true);
  assert.equal(textarea.value, "one two three");
  assert.deepEqual([textarea.selectionStart, textarea.selectionEnd], [8, 13]);
  assert.equal(editor.redo(root), true);
  assert.equal(textarea.value, "1 2 three");
});

test("a replacement moves past what the user typed since, and is refused when they typed inside its range", async () => {
  const { root, textarea } = start("abc def");
  textarea.setSelectionRange(0, 0);
  textarea.type("XY");

  // Asked for in the text as it was before the typing, version 0.
  assert.notEqual(await editor.replace(root, 0, [[4, 7, "DEF"]]), null);
  assert.equal(textarea.value, "XYabc DEF");

  textarea.setSelectionRange(3, 3);
  textarea.type("!");
  assert.equal(await editor.replace(root, 2, [[2, 5, "---"]]), null);
  assert.equal(textarea.value, "XYa!bc DEF");
});

test("a replacement waits for a command the component has not answered", async () => {
  const { root, textarea, component } = start("text");
  textarea.setSelectionRange(0, 4);
  component.answer = () => [0, 4, "**text**", 2, 4];
  textarea.key("b", { ctrlKey: true });

  const answer = editor.replace(root, 0, [[4, 4, "!"]]);
  assert.equal(textarea.value, "text");

  await component.release();
  assert.notEqual(await answer, null);
  assert.equal(textarea.value, "**text**!");
});

test("selecting moves the selection and scrolls it into view, without a report of its own", () => {
  const lines = Array.from({ length: 40 }, (_, index) => "line " + index).join("\n");
  const { root, textarea, component } = start(lines);

  editor.select(root, 7 * 30, 7 * 30 + 4);
  runFrames();

  assert.deepEqual([textarea.selectionStart, textarea.selectionEnd], [210, 214]);
  assert.ok(textarea.scrollTop > 0);
  assert.equal(calls(component, "SelectionChanged").length, 0);
});

test("the selection is reported once a frame when it moves", () => {
  const { textarea, component } = start("abc");

  textarea.setSelectionRange(1, 1);
  textarea.dispatch("keyup");
  textarea.dispatch("selectionchange");
  runFrames();
  textarea.dispatch("mouseup");
  runFrames();

  assert.deepEqual(calls(component, "SelectionChanged"), [[1, 1, false]]);
});

test("the view is reported only while the component asks to hear of it", () => {
  const { root, textarea, component } = start("abc");

  textarea.dispatch("scroll");
  runFrames();
  editor.watchView(root, true);
  textarea.dispatch("scroll");
  textarea.type("d");
  runFrames();

  assert.equal(calls(component, "ViewChanged").length, 1);
});

test("marks are drawn behind the text in their colors, and the one added last on top", () => {
  const { root, layer } = start("one two three");

  editor.addMark(root, 1, 0, 0, 7, Background, "yellow");
  editor.addMark(root, 2, 0, 4, 13, Underline, "red");

  assert.deepEqual(marked(layer), [
    ["one ", "background:linear-gradient(yellow,yellow)"],
    ["two", "background:linear-gradient(red,red) 0 100%/100% max(1px,.08em) no-repeat,linear-gradient(yellow,yellow)"],
    [" three", "background:linear-gradient(red,red) 0 100%/100% max(1px,.08em) no-repeat"],
  ]);
});

test("a foreground mark colors its text over the syntax colors, with the one added last winning, and the marks behind it", () => {
  const { root, layer } = start("one two three");
  editor.applySpans(root, 0, patchBytes(0, 0, 0, [[0, 3, 1]]));

  editor.addMark(root, 1, 0, 0, 7, Foreground, "green");
  editor.addMark(root, 2, 0, 4, 13, Foreground, "rgb(255 0 0)");
  editor.addMark(root, 3, 0, 8, 13, Background, "yellow");

  // The color is on the span that has the syntax class, so it is drawn instead of the class's color.
  assert.match(layer.children[0].html, /^<span class="pmd-sx-marker" style="color:green">one<\/span>/);
  assert.deepEqual(marked(layer), [
    [" ", "color:green"],
    ["two", "color:rgb(255 0 0)"],
    [" ", "color:rgb(255 0 0)"],
    ["three", "background:linear-gradient(yellow,yellow);color:rgb(255 0 0)"],
  ]);
});

test("a mark keeps text typed inside it, and not text typed where it starts or ends", () => {
  const { root, textarea, layer } = start("a bc d");
  editor.addMark(root, 1, 0, 2, 4, Strikethrough, "blue");

  for (const [at, text] of [[2, "<"], [5, ">"], [4, "x"]]) {
    textarea.setSelectionRange(at, at);
    textarea.type(text);
  }

  assert.equal(textarea.value, "a <bxc> d");
  assert.deepEqual(marked(layer).map(([text]) => text), ["bxc"]);
});

test("a mark goes when its text is deleted, and does not come back with an undo", () => {
  const { root, textarea, layer } = start("a bc d");
  editor.addMark(root, 1, 0, 2, 4, Background, "blue");

  textarea.setSelectionRange(1, 5);
  textarea.type("");
  editor.undo(root);

  assert.equal(textarea.value, "a bc d");
  assert.deepEqual(marked(layer), []);
});

test("a mark added for an older text moves with the edits made since", () => {
  const { root, textarea, layer } = start("abc");
  textarea.setSelectionRange(0, 0);
  textarea.type(">>");

  editor.addMark(root, 1, 0, 1, 2, Background, "blue");

  assert.deepEqual(marked(layer).map(([text]) => text), ["b"]);
});

test("marks are removed by id, all together, and when the host sets a text", () => {
  const { root, layer } = start("abc");
  editor.addMark(root, 1, 0, 0, 1, Background, "blue");
  editor.addMark(root, 2, 0, 1, 2, Background, "red");
  editor.addMark(root, 3, 0, 2, 3, Background, "green");

  editor.removeMarks(root, [2]);
  assert.deepEqual(marked(layer).map(([text]) => text), ["a", "c"]);
  editor.removeMarks(root);
  assert.deepEqual(marked(layer), []);

  editor.addMark(root, 4, 0, 0, 1, Background, "blue");
  editor.setText(root, "xyz");
  assert.deepEqual(marked(layer), []);
});

test("a preview inserts the proposed text after the range, struck through, and reports where it is", async () => {
  const { root, textarea, layer, component } = start("say hi there");

  const answer = await editor.previewReplace(root, 7, 0, 4, 6, "hello");

  assert.equal(textarea.value, "say hihello there");
  assert.notEqual(answer, null);
  assert.deepEqual(marked(layer).map(([text]) => text), ["hi", "hello"]);
  assert.deepEqual(calls(component, "PreviewChanged"), [[7, 0, 4, 2, 5]]);
});

test("the user cannot type into the proposed text or delete it, but can edit the range", async () => {
  const { root, textarea } = start("say hi there");
  await editor.previewReplace(root, 1, 0, 4, 6, "hello");

  textarea.setSelectionRange(8, 8);
  assert.equal(textarea.dispatch("beforeinput", { inputType: "insertText", data: "x" }).defaultPrevented, true);
  textarea.setSelectionRange(11, 11);
  assert.equal(textarea.dispatch("beforeinput", { inputType: "deleteContentBackward" }).defaultPrevented, true);
  textarea.setSelectionRange(5, 5);
  assert.equal(textarea.dispatch("beforeinput", { inputType: "insertText", data: "x" }).defaultPrevented, false);
  textarea.setSelectionRange(6, 6);
  assert.equal(textarea.dispatch("beforeinput", { inputType: "deleteContentBackward" }).defaultPrevented, false);
});

test("accepting leaves one step that makes the replacement, after the edits made meanwhile", async () => {
  const { root, textarea, component } = start("say hi there");
  await editor.previewReplace(root, 1, 0, 4, 6, "hello");
  textarea.setSelectionRange(textarea.value.length, textarea.value.length);
  textarea.type("!");

  assert.notEqual(await editor.resolvePreview(root, 1, true), null);

  assert.equal(textarea.value, "say hello there!");
  assert.equal(component.textFrom("say hi there"), "say hello there!");
  assert.equal(calls(component, "PreviewChanged").at(-1)[1], 2);
  editor.undo(root);
  assert.equal(textarea.value, "say hi there!");
  editor.undo(root);
  assert.equal(textarea.value, "say hi there");
  assert.equal(editor.undo(root), false);
});

test("rejecting removes the proposed text and leaves nothing to undo for it", async () => {
  const { root, textarea } = start("say hi there");
  textarea.setSelectionRange(0, 0);
  textarea.type("> ");
  await editor.previewReplace(root, 1, 1, 6, 8, "hello");
  textarea.setSelectionRange(0, 0);
  textarea.type("#");

  assert.notEqual(await editor.resolvePreview(root, 1, false), null);

  assert.equal(textarea.value, "#> say hi there");
  editor.undo(root);
  assert.equal(textarea.value, "> say hi there");
  editor.undo(root);
  assert.equal(textarea.value, "say hi there");
});

test("undoing the preview's step stops it until it is redone, and an edit then ends it", async () => {
  const { root, textarea, component } = start("say hi there");
  await editor.previewReplace(root, 1, 0, 4, 6, "hello");
  const states = () => calls(component, "PreviewChanged").map(args => args[1]);

  editor.undo(root);
  assert.equal(textarea.value, "say hi there");
  assert.equal(await editor.resolvePreview(root, 1, true), null);
  editor.redo(root);
  assert.equal(textarea.value, "say hihello there");
  editor.undo(root);
  textarea.setSelectionRange(0, 0);
  textarea.type("x");

  assert.deepEqual(states(), [0, 1, 0, 1, 2]);
});

test("a change from code to the proposed text ends the preview and keeps the text", async () => {
  const { root, textarea, component } = start("say hi there");
  await editor.previewReplace(root, 1, 0, 4, 6, "hello");

  await editor.replace(root, 1, [[6, 11, "HELLO"]]);

  assert.equal(textarea.value, "say hiHELLO there");
  assert.equal(calls(component, "PreviewChanged").at(-1)[1], 2);
  assert.equal(await editor.resolvePreview(root, 1, false), null);
});

// A text's body that measures probes as a font does: 16px high, and as wide as the letters' widths add up to.
function measuringBody(widthOf) {
  const appended = [], attributes = new Map();
  const body = {
    className: "pmd-editor-body",
    clientWidth: 600,
    appended,
    attributes,
    append: probe => appended.push(probe),
    setAttribute: (name, value) => attributes.set(name, value),
    removeAttribute: name => attributes.delete(name),
  };
  globalThis.document = {
    createElement: () => {
      const probe = { style: {}, removed: false, textContent: "" };
      probe.getBoundingClientRect = () => ({
        height: 16,
        width: [...probe.textContent].reduce((sum, letter) => sum + widthOf(letter), 0),
      });
      probe.remove = () => { probe.removed = true; };
      return probe;
    },
  };
  return body;
}

test("a line spacing sets the line height to that many times the font's natural one, measured beside the text", () => {
  const body = measuringBody(() => 8);
  try {
    const root = new FakeRoot("text"), component = new FakeComponent();
    root.textarea.parentElement = body;
    root.style.removeProperty = name => { delete root.style[name]; };

    editor.init(root, component, "text", ["", "pmd-sx-marker"], false, false, [true, 1.25]);
    assert.equal(root.style["--pmd-editor-line-height"], "20px");
    const lines = body.appended.filter(probe => probe.style.cssText.includes("line-height:normal"));
    assert.equal(lines.length, 1);
    assert.equal(body.appended.every(probe => probe.removed), true);

    editor.lineSpacing(root, 0);
    assert.equal(root.style["--pmd-editor-line-height"], undefined);

    // The text's column is centred in the area but for the scroll bar.
    root.textarea.offsetWidth = 400;
    root.textarea.clientWidth = 385;
    FakeResizeObserver.last.callback();
    assert.equal(root.style["--pmd-body-width"], "585px");
  } finally {
    delete globalThis.document;
  }
});

test("a proportional font is marked on the text's body, and a monospaced one is not", () => {
  let proportional = true;
  const body = measuringBody(letter => (proportional ? { i: 3, W: 12 }[letter] : 8));
  try {
    const root = new FakeRoot("text"), component = new FakeComponent();
    root.textarea.parentElement = body;
    root.style.removeProperty = name => { delete root.style[name]; };

    editor.init(root, component, "text", ["", "pmd-sx-marker"]);
    assert.equal(body.attributes.has("data-pmd-proportional"), true);
    assert.equal(body.appended.every(probe => probe.removed), true);

    // A font that changes, as a web font that loads late does, is measured again when the text is resized.
    proportional = false;
    FakeResizeObserver.last.callback();
    assert.equal(body.attributes.has("data-pmd-proportional"), false);
  } finally {
    delete globalThis.document;
  }
});

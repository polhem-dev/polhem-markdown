// Tests of what polhem-markdown-editor.js does with text typed over a selection: a Markdown marker wraps it. Run by
// `node --test tests/js`.
import { test, beforeEach, mock } from "node:test";
import assert from "node:assert/strict";
import { FakeRoot, FakeComponent, FakeResizeObserver, FakeMutationObserver } from "./fake-dom.mjs";

Object.defineProperty(globalThis, "navigator", { value: { platform: "Linux x86_64" }, configurable: true });
globalThis.ResizeObserver = FakeResizeObserver;
globalThis.MutationObserver = FakeMutationObserver;
globalThis.requestAnimationFrame = () => 0;
globalThis.getComputedStyle = () => ({ paddingTop: "8px" });
const editor = await import("../../src/Polhem.Markdown.Blazor/wwwroot/polhem-markdown-editor.js");

beforeEach(() => {
  mock.method(Date, "now", () => 1_000_000);
});

function start(text) {
  const root = new FakeRoot(text), component = new FakeComponent();
  editor.init(root, component, text, [""]);
  return { root, component, textarea: root.textarea };
}

// The component's answer to `wrap`, as MarkdownFormatter.WrapSelection works it out for a selection of words.
function wrapping(textarea) {
  const closing = { "[": "]", "(": ")" };
  return (command, version, at, length, marker) => command === "wrap"
    ? [at, length, marker + textarea.value.slice(at, at + length) + (closing[marker] ?? marker), at + 1, length]
    : null;
}

function typeOver(textarea, data, properties = {}) {
  return textarea.dispatch("beforeinput", { inputType: "insertText", data, ...properties });
}

test("a marker typed over the selection asks the component to wrap it, as one step that undoes to the selection", async () => {
  const { root, textarea, component } = start("a word b");
  component.answer = wrapping(textarea);
  textarea.setSelectionRange(2, 6);

  assert.ok(typeOver(textarea, "*").defaultPrevented);
  await component.release();

  assert.deepEqual(component.commands, [["wrap", 0, 2, 4, "*"]]);
  assert.equal(textarea.value, "a *word* b");
  assert.deepEqual([textarea.selectionStart, textarea.selectionEnd], [3, 7]);
  assert.equal(component.textFrom("a word b"), "a *word* b");
  editor.undo(root);
  assert.equal(textarea.value, "a word b");
  assert.deepEqual([textarea.selectionStart, textarea.selectionEnd], [2, 6]);
});

test("each marker is sent, and an asterisk typed twice makes the selection bold", async () => {
  const { textarea, component } = start("word");
  component.answer = wrapping(textarea);
  textarea.setSelectionRange(0, 4);

  for (const marker of ["*", "*", "_", "`", "~", "[", "("]) {
    typeOver(textarea, marker);
    await component.release();
  }

  assert.equal(textarea.value, "**_`~[(word)]~`_**");
  assert.deepEqual(component.commands.map(args => args[4]), ["*", "*", "_", "`", "~", "[", "("]);
});

test("with nothing selected, or another character, the text is typed as usual and nothing is asked", () => {
  const { textarea, component } = start("a b");

  textarea.setSelectionRange(2, 2);
  textarea.type("*");
  textarea.setSelectionRange(0, 1);
  textarea.type("x");
  textarea.setSelectionRange(0, 1);
  textarea.type("**");

  assert.equal(textarea.value, "** *b");
  assert.equal(component.commands.length, 0);
});

test("a marker an input method composed replaces the selection as usual", () => {
  const { textarea, component } = start("a word b");
  textarea.setSelectionRange(2, 6);

  assert.equal(typeOver(textarea, "*", { isComposing: true }).defaultPrevented, false);
  textarea.dispatch("compositionstart");
  assert.equal(typeOver(textarea, "*").defaultPrevented, false);
  assert.equal(typeOver(textarea, "*", { inputType: "insertCompositionText" }).defaultPrevented, false);

  assert.equal(component.commands.length, 0);
});

test("when the component has no edit, the marker replaces the selection, as typing it would", async () => {
  const { textarea, component } = start("a   b");
  textarea.setSelectionRange(1, 4);

  typeOver(textarea, "*");
  await component.release();

  assert.equal(textarea.value, "a*b");
  assert.equal(component.textFrom("a   b"), "a*b");
});

test("a marker typed while a command waits wraps the selection after it", async () => {
  const { textarea, component } = start("word");
  component.answer = wrapping(textarea);
  textarea.setSelectionRange(0, 4);

  typeOver(textarea, "*");
  typeOver(textarea, "*");
  await component.release();

  assert.equal(textarea.value, "**word**");
  assert.equal(component.commands.length, 2);
});

test("a marker typed over the proposed text of a pending preview is refused, as any typing there is", () => {
  const { root, textarea, component } = start("one two three");
  editor.previewReplace(root, 1, 0, 4, 7, "2");
  textarea.setSelectionRange(7, 8);

  assert.ok(typeOver(textarea, "*").defaultPrevented);

  assert.equal(textarea.value, "one two2 three");
  assert.equal(component.commands.length, 0);
});

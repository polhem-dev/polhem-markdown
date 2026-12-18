// Tests of the keys that expand and shrink the selection in polhem-markdown-editor.js (polhem-dev/polhem-markdown#238):
// which keys they are on each platform, and what the page does with the component's answer. The ranges are worked out by
// the component, tested in MarkdownEditorExpandSelectionTests. Run by `node --test tests/js`.
import { test } from "node:test";
import assert from "node:assert/strict";
import { FakeRoot, FakeComponent, FakeResizeObserver, FakeMutationObserver } from "./fake-dom.mjs";

globalThis.ResizeObserver = FakeResizeObserver;
globalThis.MutationObserver = FakeMutationObserver;
globalThis.requestAnimationFrame = () => 0;
globalThis.getComputedStyle = () => ({ paddingTop: "8px" });

// The module reads the platform once, when it loads, so each platform gets an instance of its own.
const modulePath = "../../src/Polhem.Markdown.Blazor/wwwroot/polhem-markdown-editor.js";
Object.defineProperty(globalThis, "navigator", { value: { platform: "Linux x86_64" }, configurable: true });
const elsewhere = await import(modulePath);
Object.defineProperty(globalThis, "navigator", { value: { platform: "MacIntel" }, configurable: true });
const mac = await import(`${modulePath}?mac`);

const text = "## Install\n\nIt works offline,\nwith your model. Really.\n";

function start(module, readOnly = false) {
  const root = new FakeRoot(text), component = new FakeComponent();
  module.init(root, component, text, [""]);
  root.textarea.readOnly = readOnly;
  root.textarea.setSelectionRange(24, 24);
  // The component's answer: "offline" for expanding, the caret for shrinking.
  component.answer = (command, version, at) =>
    command === "expandSelection" ? [at, 0, "", 21, 7] : command === "shrinkSelection" ? [at, 0, "", 24, 0] : null;
  return { root, component, textarea: root.textarea };
}

const chord = { shiftKey: true, altKey: true };
const macChord = { ctrlKey: true, shiftKey: true, metaKey: true };

test("Shift+Alt with an arrow asks the component, and selects what it answers without changing the text", async () => {
  const { component, textarea } = start(elsewhere);

  assert.ok(textarea.key("ArrowRight", chord).defaultPrevented);
  await component.release();
  assert.deepEqual([textarea.selectionStart, textarea.selectionEnd], [21, 28]);

  assert.ok(textarea.key("ArrowLeft", chord).defaultPrevented);
  await component.release();
  assert.deepEqual([textarea.selectionStart, textarea.selectionEnd], [24, 24]);

  assert.deepEqual(component.commands, [["expandSelection", 0, 24, 0, null], ["shrinkSelection", 0, 21, 7, null]]);
  assert.equal(textarea.value, text);
  assert.equal(component.edits.length, 0);
});

test("the keys work when the editor is read-only", async () => {
  const { component, textarea } = start(elsewhere, true);

  assert.ok(textarea.key("ArrowRight", chord).defaultPrevented);
  await component.release();

  assert.deepEqual([textarea.selectionStart, textarea.selectionEnd], [21, 28]);
});

test("selecting leaves nothing to undo", async () => {
  const { root, component, textarea } = start(elsewhere);
  textarea.key("ArrowRight", chord);
  await component.release();

  elsewhere.undo(root);

  assert.equal(textarea.value, text);
  assert.equal(component.edits.length, 0);
});

test("a key pressed while a command waits for its answer is run after it", async () => {
  const { component, textarea } = start(elsewhere);
  textarea.key("ArrowRight", chord);
  textarea.key("ArrowLeft", chord);

  assert.equal(component.commands.length, 1);
  await component.release();

  assert.deepEqual(component.commands.map(args => args[0]), ["expandSelection", "shrinkSelection"]);
  assert.deepEqual([textarea.selectionStart, textarea.selectionEnd], [24, 24]);
});

test("away from a Mac, the Mac's keys and Shift+Alt with another arrow are left to the browser", () => {
  const { component, textarea } = start(elsewhere);

  assert.ok(!textarea.key("ArrowRight", macChord).defaultPrevented);
  assert.ok(!textarea.key("ArrowUp", chord).defaultPrevented);
  assert.ok(!textarea.key("ArrowRight", { shiftKey: true }).defaultPrevented);

  assert.equal(component.commands.length, 0);
});

test("on a Mac, Ctrl+Shift+Cmd with an arrow expands and shrinks, and Shift+Option with an arrow selects by word", async () => {
  const { component, textarea } = start(mac);

  assert.ok(!textarea.key("ArrowRight", chord).defaultPrevented);
  assert.ok(textarea.key("ArrowRight", macChord).defaultPrevented);
  await component.release();
  assert.ok(textarea.key("ArrowLeft", macChord).defaultPrevented);
  await component.release();

  assert.deepEqual(component.commands.map(args => args[0]), ["expandSelection", "shrinkSelection"]);
});

// Tests of Tab and Shift+Tab in a pipe table in polhem-markdown-editor.js: the module decides whether the caret is in a
// table and asks the component for the edit. Run by `node --test tests/js`.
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
  return { root, textarea: root.textarea, component };
}

const table = "| a | b |\n|---|---|\n| c | d |";
const aligned = "| a   | b   |\n| --- | --- |\n| c   | d   |";

test("Tab and Shift+Tab in a table ask for the next and the previous cell, and apply the edit as one step", async () => {
  const { root, textarea, component } = start(table);
  component.answer = command => command === "nextCell" ? [0, table.length, aligned, 8, 1] : null;
  textarea.setSelectionRange(3, 3);

  assert.ok(textarea.key("Tab").defaultPrevented);
  await component.release();
  assert.equal(textarea.value, aligned);
  assert.deepEqual([textarea.selectionStart, textarea.selectionEnd], [8, 9]);

  assert.ok(textarea.key("Tab", { shiftKey: true }).defaultPrevented);
  await component.release();

  assert.deepEqual(component.commands.map(args => args.slice(0, 4)), [["nextCell", 0, 3, 0], ["previousCell", 1, 8, 1]]);
  editor.undo(root);
  assert.equal(textarea.value, table);
  assert.deepEqual([textarea.selectionStart, textarea.selectionEnd], [3, 3]);
});

test("an answer that changes no text only selects, and leaves nothing to undo", async () => {
  const { root, textarea, component } = start(aligned);
  component.answer = () => [14, 0, "", 2, 1];
  textarea.setSelectionRange(9, 9);

  textarea.key("Tab", { shiftKey: true });
  await component.release();

  assert.equal(textarea.value, aligned);
  assert.deepEqual([textarea.selectionStart, textarea.selectionEnd], [2, 3]);
  assert.equal(component.edits.length, 0);
  assert.equal(editor.undo(root), false);
});

test("Tab is taken on every row of a table, the delimiter row and the last included", () => {
  for (const at of [2, 16, table.length]) {
    const { textarea } = start(table);
    textarea.setSelectionRange(at, at);
    assert.ok(textarea.key("Tab").defaultPrevented, "at " + at);
  }
});

test("Tab outside a table moves the focus on, as it does anywhere", () => {
  const texts = [
    ["a | b\n| c | d |", 2],
    ["text | with bar\n| a | b |\n|---|---|", 2],
    ["| a | b |\n|---|---|\n\nafter", 22],
    ["```\n| a | b |\n|---|---|\n```", 6],
    ["a \\| b\n|---|", 2],
    [table, -1],
  ];
  for (const [text, at] of texts) {
    const { textarea } = start(text);
    if (at < 0) textarea.setSelectionRange(2, 22);
    else textarea.setSelectionRange(at, at);
    assert.equal(textarea.key("Tab").defaultPrevented, false, text);
  }
});

test("a table after a closed fence is a table", () => {
  const { textarea } = start("```\ncode\n```\n\n" + table);
  textarea.setSelectionRange(16, 16);

  assert.ok(textarea.key("Tab").defaultPrevented);
});

test("Tab on a list item still moves the item, and the host's call aligns a table", async () => {
  const { root, textarea, component } = start("- a\n- b | c");
  textarea.setSelectionRange(7, 7);

  textarea.key("Tab");
  editor.formatTable(root);
  await component.release();

  assert.deepEqual(component.commands.map(args => args[0]), ["indent", "formatTable"]);
});

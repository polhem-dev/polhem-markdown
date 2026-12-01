// Tests of the parts of polhem-markdown-editor.js that copy, cut, paste and select all: the keys with nothing selected,
// and the commands a host calls. Run by `node --test tests/js`.
import { test, beforeEach, mock } from "node:test";
import assert from "node:assert/strict";
import { FakeRoot, FakeComponent, FakeResizeObserver, FakeMutationObserver } from "./fake-dom.mjs";

const clipboard = { text: "", refuse: false };
Object.defineProperty(globalThis, "navigator", {
  value: {
    platform: "Linux x86_64",
    clipboard: {
      writeText: async text => { if (clipboard.refuse) throw new Error("Refused."); clipboard.text = text; },
      readText: async () => { if (clipboard.refuse) throw new Error("Refused."); return clipboard.text; },
    },
  },
  configurable: true,
});
globalThis.ResizeObserver = FakeResizeObserver;
globalThis.MutationObserver = FakeMutationObserver;
const frames = [];
globalThis.requestAnimationFrame = callback => frames.push(callback);
globalThis.getComputedStyle = () => ({ paddingTop: "8px" });
const runFrames = () => { while (frames.length) frames.shift()(); };
const editor = await import("../../src/Polhem.Markdown.Blazor/wwwroot/polhem-markdown-editor.js");

beforeEach(() => {
  frames.length = 0;
  clipboard.text = "";
  clipboard.refuse = false;
  mock.method(Date, "now", () => 1_000_000);
});

function start(text) {
  const root = new FakeRoot(text), component = new FakeComponent();
  editor.init(root, component, text, ["", "pmd-sx-marker"]);
  root.textarea.setSelectionRange(0, 0);
  runFrames();
  component.calls.length = 0;
  return { root, component, textarea: root.textarea };
}

// A copy or cut event, with the data the page puts on the clipboard.
function clipboardEvent(textarea, type) {
  const data = {};
  const event = textarea.dispatch(type, { clipboardData: { setData: (format, value) => { data[format] = value; } } });
  return { prevented: event.defaultPrevented, text: data["text/plain"] };
}

test("copying with nothing selected takes the caret's whole line, with its line break", () => {
  const { textarea } = start("one\ntwo\nthree");
  textarea.setSelectionRange(5, 5);

  assert.deepEqual(clipboardEvent(textarea, "copy"), { prevented: true, text: "two\n" });
  textarea.setSelectionRange(10, 10);
  assert.deepEqual(clipboardEvent(textarea, "copy"), { prevented: true, text: "three" });

  // A selection is the browser's to copy.
  textarea.setSelectionRange(0, 2);
  assert.deepEqual(clipboardEvent(textarea, "copy"), { prevented: false, text: undefined });
});

test("cutting with nothing selected removes the whole line as one step to undo, unless the editor is read-only", () => {
  const { root, textarea, component } = start("one\ntwo\nthree");
  textarea.setSelectionRange(5, 5);

  assert.equal(clipboardEvent(textarea, "cut").text, "two\n");
  assert.equal(textarea.value, "one\nthree");
  assert.equal(component.textFrom("one\ntwo\nthree"), "one\nthree");
  assert.equal(editor.undo(root), true);
  assert.equal(textarea.value, "one\ntwo\nthree");

  textarea.readOnly = true;
  textarea.setSelectionRange(0, 0);
  assert.equal(clipboardEvent(textarea, "cut").text, "one\n");
  assert.equal(textarea.value, "one\ntwo\nthree");
});

test("the copy and cut commands put the text on the clipboard, and cut removes it only once it is there", async () => {
  const { root, textarea } = start("one two");
  textarea.setSelectionRange(4, 7);

  assert.equal(await editor.copy(root, false), true);
  assert.equal(clipboard.text, "two");
  assert.equal(textarea.value, "one two");

  assert.equal(await editor.copy(root, true), true);
  assert.equal(textarea.value, "one ");

  clipboard.refuse = true;
  textarea.setSelectionRange(0, 3);
  assert.equal(await editor.copy(root, true), false);
  assert.equal(textarea.value, "one ");
});

test("the paste command pastes over the selection as one step, with its line breaks as the textarea's", async () => {
  const { root, textarea } = start("a b");
  textarea.setSelectionRange(2, 3);
  clipboard.text = "x\r\ny";

  assert.equal(await editor.paste(root), true);

  assert.equal(textarea.value, "a x\ny");
  assert.equal(editor.undo(root), true);
  assert.equal(textarea.value, "a b");

  clipboard.refuse = true;
  assert.equal(await editor.paste(root), false);
  textarea.readOnly = true;
  clipboard.refuse = false;
  assert.equal(await editor.paste(root), false);
  assert.equal(textarea.value, "a b");
});

test("the paste command asks the component to make a link of an address pasted over a selection", async () => {
  const { root, textarea, component } = start("see docs");
  textarea.setSelectionRange(4, 8);
  clipboard.text = "https://example.com";

  assert.equal(await editor.paste(root), true);

  assert.deepEqual(component.commands.map(([command, , , , argument]) => [command, argument]), [["pasteLink", "https://example.com"]]);
});

test("select all selects the whole text, and the selection reports which end the caret is at", () => {
  const { root, textarea, component } = start("abc");

  assert.deepEqual(editor.selectAll(root), [0, 3]);

  textarea.setSelectionRange(1, 2);
  textarea.selectionDirection = "backward";
  textarea.dispatch("select");
  runFrames();
  assert.deepEqual(component.calls.filter(call => call.method === "SelectionChanged").map(call => call.args), [[1, 2, true]]);
});

// Tests of the parts of polhem-markdown-editor.js that find and replace: the matches the component sends, drawn and moved
// with the edits, the keys of find in the text and in the find bar, and scrolling a match out from under the bar. Run by
// `node --test tests/js`.
import { test, beforeEach, mock } from "node:test";
import assert from "node:assert/strict";
import { FakeRoot, FakeComponent, FakeResizeObserver, FakeMutationObserver } from "./fake-dom.mjs";

Object.defineProperty(globalThis, "navigator", { value: { platform: "Linux x86_64" }, configurable: true });
globalThis.ResizeObserver = FakeResizeObserver;
globalThis.MutationObserver = FakeMutationObserver;
const frames = [];
globalThis.requestAnimationFrame = callback => frames.push(callback);
globalThis.getComputedStyle = () => ({ paddingTop: "8px" });
const runFrames = () => { while (frames.length) frames.shift()(); };

// A range in one line of the layer, ten pixels a character, on that line's row.
class FakeRange {
  setStart(node, offset) { this.node = node; this.start = offset; }
  setEnd(node, offset) { this.end = offset; this.endNode = node; }
  getClientRects() {
    const box = this.node.line.getBoundingClientRect();
    return [{ left: 10 * this.start, top: box.top, width: 10 * (this.end - this.start), height: box.height }];
  }
  getBoundingClientRect() { return this.getClientRects()[0]; }
}
globalThis.document = { createRange: () => new FakeRange(), activeElement: null };

const editor = await import("../../src/Polhem.Markdown.Blazor/wwwroot/polhem-markdown-editor.js");

const kinds = ["", "pmd-sx-marker"];
const findColor = "var(--pmd-find,rgba(255,213,0,.4))", currentColor = "var(--pmd-find-current,rgba(255,150,50,.8))";

beforeEach(() => {
  frames.length = 0;
  mock.method(Date, "now", () => 1_000_000);
});

// A find bar over the top right of the text, from x 200 to 400 and 40 high, as the component renders it.
class FakeBar {
  constructor() {
    this.attributes = {};
    this.offsetHeight = 40;
  }
  getAttribute(name) { return this.attributes[name] ?? null; }
  setAttribute(name, value) { this.attributes[name] = value; }
  removeAttribute(name) { delete this.attributes[name]; }
  getBoundingClientRect() { return { left: 200, right: 400, top: 8, bottom: 48 }; }
  contains(element) { return element === this.field; }
}

function start(text, { bar = null } = {}) {
  const root = new FakeRoot(text), component = new FakeComponent();
  if (bar) {
    const querySelector = root.querySelector.bind(root);
    root.querySelector = selector => selector === ".pmd-editor-find" ? bar : querySelector(selector);
  }
  editor.init(root, component, text, kinds);
  root.textarea.setSelectionRange(0, 0);
  runFrames();
  component.calls.length = 0;
  return { root, component, textarea: root.textarea, layer: root.layer };
}

function calls(component, method) {
  return component.calls.filter(call => call.method === method).map(call => call.args);
}

// The runs of text drawn with a background, and the background.
function marked(layer) {
  const runs = [];
  for (const line of layer.children) {
    for (const match of line.html.matchAll(/<span style="background:([^"]*)">([^<]*)<\/span>/g)) runs.push([match[2], match[1]]);
  }
  return runs;
}

const fill = color => "linear-gradient(" + color + "," + color + ")";

test("the matches are drawn with the find colors, the current one in its own, under the host's marks", () => {
  const { root, layer } = start("one two one");
  editor.addMark(root, 1, 0, 8, 9, 0, "red");

  editor.showFind(root, 0, [0, 3, 8, 11], 1, false);

  assert.deepEqual(marked(layer), [
    ["one", fill(findColor)],
    ["o", fill("red") + "," + fill(currentColor)],
    ["ne", fill(currentColor)],
  ]);
});

test("the matches move past the edits made since they were found, and with each edit after", () => {
  const { root, textarea, layer } = start("abc abc");
  textarea.type("Z");

  // Found in the text before the typing, version 0: the second match is selected where it now is.
  const answer = editor.showFind(root, 0, [0, 3, 4, 7], 1, true);

  assert.deepEqual(answer, [5, 8]);
  assert.deepEqual([textarea.selectionStart, textarea.selectionEnd], [5, 8]);
  textarea.setSelectionRange(0, 0);
  textarea.type("!");
  assert.deepEqual(marked(layer).map(([text]) => text), ["abc", "abc"]);
  assert.equal(layer.textContent, "!Zabc abc\n");

  // A match deleted whole is gone.
  textarea.setSelectionRange(2, 5);
  textarea.type("");
  assert.deepEqual(marked(layer).map(([text]) => text), ["abc"]);

  editor.endFind(root);
  assert.deepEqual(marked(layer), []);
});

test("the command key with F asks the component to find the selection, when it is on one line", () => {
  const { root, textarea, component } = start("one\ntwo");
  textarea.setSelectionRange(0, 3);

  assert.equal(textarea.key("f", { ctrlKey: true }).defaultPrevented, true);
  textarea.setSelectionRange(0, 5);
  textarea.key("f", { ctrlKey: true });
  textarea.key("h", { ctrlKey: true });

  assert.deepEqual(calls(component, "FindKey"), [["open", "one"], ["open", null], ["openReplace", null]]);

  // A read-only editor finds too, and the keys go to the browser when the host says so.
  textarea.readOnly = true;
  textarea.key("f", { ctrlKey: true });
  assert.equal(calls(component, "FindKey").length, 4);
  editor.findKeys(root, false);
  assert.equal(textarea.key("f", { ctrlKey: true }).defaultPrevented, false);
  assert.equal(calls(component, "FindKey").length, 4);
});

test("F3 goes through the matches only while there are some", () => {
  const { root, textarea, component } = start("a a");

  assert.equal(textarea.key("F3").defaultPrevented, false);
  editor.showFind(root, 0, [0, 1, 2, 3], 0, false);
  textarea.key("F3");
  textarea.key("F3", { shiftKey: true });

  assert.deepEqual(calls(component, "FindKey"), [["next", null], ["previous", null]]);
});

test("in the find bar, Enter goes through the matches, replaces in the replacement's box, and Escape closes it", () => {
  const { root, component } = start("text");
  const element = replace => ({ closest: selector => selector === ".pmd-editor-find" || (replace && selector === ".pmd-editor-find-replace") ? {} : null });
  const key = (target, key, modifiers = {}) => root.dispatch("keydown", { target, key, shiftKey: false, ctrlKey: false, metaKey: false, altKey: false, ...modifiers });
  const field = element(false), replacement = element(true);

  assert.equal(key(field, "Enter").defaultPrevented, true);
  key(field, "Enter", { shiftKey: true });
  key(replacement, "Enter");
  key(replacement, "Enter", { ctrlKey: true });
  key(field, "Escape");
  key(field, "f", { ctrlKey: true });
  assert.equal(key(field, "a").defaultPrevented, false);

  assert.deepEqual(calls(component, "FindKey").map(([action]) => action), ["next", "previous", "replace", "replaceAll", "close", "open"]);
});

test("a match out of view is scrolled a third of the way down", () => {
  const lines = Array.from({ length: 40 }, (_, index) => "line " + index);
  const { root, textarea, layer } = start(lines.join("\n"));
  textarea.scrollHeight = 40 * 20 + 16;
  const at = lines.slice(0, 25).join("\n").length + 1;

  editor.showFind(root, 0, [at, at + 4], 0, true);

  // Line 25 starts at 8 + 25 * 20 = 508 in the text; a third of the 300 high view above it is 100.
  assert.equal(textarea.scrollTop, 408);
  assert.equal(layer.scrollTop, 408);
});

test("a match under the find bar that scrolling cannot uncover moves the bar to the bottom until it closes", () => {
  const bar = new FakeBar();
  const { root, textarea } = start("x".repeat(25) + "abc\nabc", { bar });
  textarea.scrollHeight = 300;

  // The first match is on the first line, under the bar from x 200: the bar moves down.
  editor.showFind(root, 0, [25, 28, 29, 32], 0, true);
  assert.equal(bar.getAttribute("data-pmd-at"), "bottom");

  // The second is at the left, clear of the bar wherever it is: it stays.
  editor.showFind(root, 0, [25, 28, 29, 32], 1, true);
  assert.equal(bar.getAttribute("data-pmd-at"), "bottom");

  bar.field = {};
  globalThis.document.activeElement = bar.field;
  editor.endFind(root);
  assert.equal(bar.getAttribute("data-pmd-at"), null);
  assert.equal(textarea.focused, true);
  globalThis.document.activeElement = null;
});

test("a text the host sets takes the matches away until the component finds them again", () => {
  const { root, layer } = start("abc");
  editor.showFind(root, 0, [0, 3], 0, false);

  editor.setText(root, "xyz");

  assert.deepEqual(marked(layer), []);
});

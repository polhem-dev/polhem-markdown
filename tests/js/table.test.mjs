// Tests of the tables too wide for the viewer in polhem-markdown.js, the Blazor viewer's script module
// (polhem-dev/polhem-markdown#157).
import { test } from "node:test";
import assert from "node:assert/strict";

Object.defineProperty(globalThis, "navigator", { value: { platform: "Linux x86_64" }, configurable: true });
const viewer = await import("../../src/Polhem.Markdown.Blazor/wwwroot/polhem-markdown.js");

test("A table overflows when what it scrolls is wider than the room it has, past a pixel of rounding", () => {
  assert.equal(viewer.overflows({ scrollWidth: 900, clientWidth: 600 }), true);
  assert.equal(viewer.overflows({ scrollWidth: 601, clientWidth: 600 }), false);
  assert.equal(viewer.overflows({ scrollWidth: 400, clientWidth: 600 }), false);
});

class Node {
  constructor(classes = "") { this.classes = classes.split(" "); this.listeners = {}; }
  addEventListener(type, handler) { (this.listeners[type] ||= []).push(handler); }
  removeEventListener(type, handler) { this.listeners[type] = (this.listeners[type] || []).filter(h => h !== handler); }
  closest(selector) { return this.classes.includes(selector.slice(1)) ? this : null; }
}

function openTable() {
  const sheet = new Node("pmd-table-view-sheet");
  sheet.focus = () => { sheet.focused = true; };
  const cell = new Node("cell");
  const close = new Node("pmd-zoom-close");
  const button = { isConnected: true, focus() { this.focused = true; } };
  globalThis.document = { activeElement: button };
  const dialog = new Node("pmd-table-view");
  Object.assign(dialog, {
    open: false,
    querySelector: () => sheet,
    showModal() { this.open = true; },
    close() { this.open = false; this.fire("close", this); },
    fire(type, target) {
      for (const handler of [...(this.listeners[type] || [])]) handler({ type, target });
    },
  });
  const calls = [];
  const component = { invokeMethodAsync: name => { calls.push(name); return Promise.resolve(); } };
  viewer.openTableView(dialog, component);
  return { dialog, sheet, cell, close, button, calls };
}

test("The dialog opens with the sheet focused, and its closing gives the button back the focus and tells the viewer once", () => {
  const { dialog, sheet, button, calls } = openTable();
  assert.equal(dialog.open, true);
  assert.equal(sheet.focused, true);

  dialog.close();
  assert.equal(button.focused, true);
  assert.deepEqual(calls, ["TableViewClosed"]);
  assert.equal(Object.values(dialog.listeners).flat().length, 0);
});

test("A click on the backdrop or the close button closes it; one on the table, or a drag from it to the backdrop, does not", () => {
  const { dialog, cell, close } = openTable();
  dialog.fire("pointerdown", cell);
  dialog.fire("click", cell);
  assert.equal(dialog.open, true);

  dialog.fire("pointerdown", cell);
  dialog.fire("click", dialog);
  assert.equal(dialog.open, true);

  dialog.fire("pointerdown", dialog);
  dialog.fire("click", dialog);
  assert.equal(dialog.open, false);

  const again = openTable();
  again.dialog.fire("pointerdown", close);
  again.dialog.fire("click", close);
  assert.equal(again.dialog.open, false);
});

test("closeDialog closes an open dialog and leaves a closed one alone", () => {
  const { dialog, calls } = openTable();
  viewer.closeDialog(dialog);
  viewer.closeDialog(dialog);
  assert.deepEqual(calls, ["TableViewClosed"]);
});

test("The button stays at the frame's right edge while the frame is all in view", () => {
  assert.equal(viewer.expandOffset({ left: 100, right: 700 }, [800, 1200], 28), 4);
});

test("The button moves in by as much of the frame as the nearest clipping edge hides", () => {
  assert.equal(viewer.expandOffset({ left: 100, right: 900 }, [600, 1200], 28), 4 + 300);
  assert.equal(viewer.expandOffset({ left: -200, right: 900 }, [1200, 650], 28), 4 + 250);
});

test("The button never leaves the frame, however much of it is out of view", () => {
  assert.equal(viewer.expandOffset({ left: 100, right: 900 }, [50], 28), 4 + 800 - 28 - 8);
});

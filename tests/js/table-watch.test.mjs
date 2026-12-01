// Tests of the watching of tables too wide for the viewer in polhem-markdown.js, the Blazor viewer's script module
// (polhem-dev/polhem-markdown#157): which frames are marked as overflowing, and where the expand button goes when the
// frame is wider than what shows of it. The page is a fake with just enough for the module; browsers are checked by hand.
import { test, beforeEach } from "node:test";
import assert from "node:assert/strict";

// The observers and the frame callbacks are kept so a test runs them when it chooses.
const observers = { resize: [], mutation: [] };
let frames = [];
globalThis.ResizeObserver = class {
  constructor(callback) { this.callback = callback; this.targets = new Set(); observers.resize.push(this); }
  observe(target) { this.targets.add(target); }
  unobserve(target) { this.targets.delete(target); }
  disconnect() { this.targets.clear(); this.disconnected = true; }
  fire() { this.callback([...this.targets].map(target => ({ target }))); }
};
globalThis.MutationObserver = class {
  constructor(callback) { this.callback = callback; observers.mutation.push(this); }
  observe(target, options) { this.target = target; this.options = options; }
  disconnect() { this.disconnected = true; }
  fire() { this.callback([]); }
};
globalThis.requestAnimationFrame = callback => { frames.push(callback); return frames.length; };
const runFrames = () => { const due = frames; frames = []; for (const callback of due) callback(); };

function listenerHost() {
  return {
    listeners: {},
    addEventListener(type, handler) { (this.listeners[type] ||= []).push(handler); },
    removeEventListener(type, handler) { this.listeners[type] = (this.listeners[type] || []).filter(h => h !== handler); },
    fire(type) { for (const handler of this.listeners[type] || []) handler({ type }); },
  };
}

class Element {
  constructor(className = "", { left = 0, width = 0, overflowX = "visible", scrollWidth = width, clientWidth = width } = {}) {
    this.className = className;
    this.children = [];
    this.parentElement = null;
    this.dataset = {};
    this.style = { removeProperty(name) { delete this[name]; } };
    Object.assign(this, { left, width, overflowX, scrollWidth, clientWidth, clientLeft: 0, offsetWidth: width });
  }
  get firstElementChild() { return this.children[0] ?? null; }
  append(...children) {
    for (const child of children) { child.parentElement = this; this.children.push(child); }
    return this;
  }
  remove() {
    this.parentElement.children = this.parentElement.children.filter(child => child !== this);
    this.parentElement = null;
  }
  getBoundingClientRect() { return { left: this.left, right: this.left + this.width }; }
  has(className) { return this.className.split(" ").includes(className); }
  *descendants() { for (const child of this.children) { yield child; yield* child.descendants(); } }
  contains(other) { return [...this.descendants()].includes(other); }
  closest(selector) {
    for (let element = this; element; element = element.parentElement) if (element.has(selector.slice(1))) return element;
    return null;
  }
  querySelector(selector) {
    const name = selector.replace(":scope > .", "");
    return this.children.find(child => child.has(name)) ?? null;
  }
  querySelectorAll(selector) {
    const marked = selector.endsWith("[data-overflows]");
    return [...this.descendants()].filter(e => e.has("pmd-table-frame") && (!marked || "overflows" in e.dataset));
  }
}

const body = new Element("body");
const documentElement = new Element("html", { width: 800 });
globalThis.document = Object.assign(listenerHost(), { body, documentElement });
globalThis.window = listenerHost();
globalThis.getComputedStyle = element => ({ overflowX: element.overflowX });
Object.defineProperty(globalThis, "navigator", { value: { platform: "Linux x86_64" }, configurable: true });
const viewer = await import("../../src/Polhem.Markdown.Blazor/wwwroot/polhem-markdown.js");

// A table in its frame, with the expand button: the frame `width` wide from `left`, the table `tableWidth` wide.
function table(left, width, tableWidth) {
  const frame = new Element("pmd-table-frame", { left, width });
  const scroller = new Element("pmd-table", { left, width, scrollWidth: tableWidth, clientWidth: width });
  scroller.append(new Element("table", { left, width: tableWidth }));
  frame.append(scroller, new Element("pmd-table-expand", { width: 28 }));
  return frame;
}
const button = frame => frame.querySelector(":scope > .pmd-table-expand");

beforeEach(() => {
  observers.resize = [];
  observers.mutation = [];
  frames = [];
});

test("Only a table wider than its frame is marked, and its button stays at the frame's corner while it is all in view", () => {
  const root = new Element("pmd");
  const wide = table(0, 600, 900), narrow = table(0, 600, 300);
  root.append(wide, narrow);
  body.append(root);

  viewer.watchTables(root);

  assert.ok("overflows" in wide.dataset);
  assert.ok(!("overflows" in narrow.dataset));
  assert.equal(button(wide).style.right, "");
  assert.equal(observers.resize[0].targets.size, 4);
  viewer.unwatchTables(root);
  root.remove();
});

test("A frame cut off by a box that clips it, or by the window, gets its button at the right edge of the part in view", () => {
  const root = new Element("pmd");
  const frame = table(100, 1000, 1500);
  const box = new Element("box", { left: 0, width: 700, overflowX: "auto" });
  box.append(root.append(frame));
  body.append(box);

  viewer.watchTables(root);
  assert.equal(button(frame).style.right, `${1100 - 700 + 4}px`);

  // The box no longer clips, so the window's edge is the nearest.
  box.overflowX = "visible";
  document.fire("scroll");
  window.fire("resize");
  assert.equal(frames.length, 1, "Scrolling and resizing together place the buttons once, in the next frame.");
  runFrames();
  assert.equal(button(frame).style.right, `${1100 - 800 + 4}px`);

  // Scrolled so the frame is all in view, the button is back at the frame's corner.
  frame.width = 500;
  document.fire("scroll");
  runFrames();
  assert.equal(button(frame).style.right, "");

  viewer.unwatchTables(root);
  box.remove();
});

test("A table that grows wider than its frame is marked when its size changes, and one that shrinks loses the mark", () => {
  const root = new Element("pmd");
  const frame = table(0, 600, 300);
  body.append(root.append(frame));
  viewer.watchTables(root);
  const scroller = frame.querySelector(":scope > .pmd-table");

  scroller.scrollWidth = 900;
  observers.resize[0].fire();
  assert.ok("overflows" in frame.dataset);

  scroller.scrollWidth = 300;
  observers.resize[0].fire();
  assert.ok(!("overflows" in frame.dataset));

  viewer.unwatchTables(root);
  root.remove();
});

test("A table added later is watched, one removed is no longer, and watching the same root twice watches it once", () => {
  const root = new Element("pmd");
  body.append(root);
  viewer.watchTables(root);
  viewer.watchTables(root);
  assert.equal(observers.resize.length, 1);

  const frame = table(0, 600, 900);
  root.append(frame);
  observers.mutation[0].fire();
  assert.ok("overflows" in frame.dataset);
  assert.equal(observers.resize[0].targets.size, 2);

  frame.remove();
  observers.mutation[0].fire();
  assert.equal(observers.resize[0].targets.size, 0);

  viewer.unwatchTables(root);
  root.remove();
});

test("Unwatching stops the observers and listeners, and takes the mark and the button's offset off", () => {
  const root = new Element("pmd");
  const frame = table(100, 1000, 1500);
  body.append(root.append(frame));
  viewer.watchTables(root);
  assert.notEqual(button(frame).style.right, undefined);

  viewer.unwatchTables(root);
  viewer.unwatchTables(root);

  assert.ok(observers.resize[0].disconnected);
  assert.ok(observers.mutation[0].disconnected);
  assert.equal(document.listeners.scroll.length, 0);
  assert.equal(window.listeners.resize.length, 0);
  assert.ok(!("overflows" in frame.dataset));
  assert.equal(button(frame).style.right, undefined);
  root.remove();
});

test("A frame without a button or a table is left alone", () => {
  const root = new Element("pmd");
  const empty = new Element("pmd-table-frame", { width: 600 });
  const noButton = new Element("pmd-table-frame", { width: 600 });
  noButton.append(new Element("pmd-table", { width: 600, scrollWidth: 900, clientWidth: 600 }));
  body.append(root.append(empty, noButton));

  viewer.watchTables(root);

  assert.ok(!("overflows" in empty.dataset));
  assert.ok("overflows" in noButton.dataset);
  viewer.unwatchTables(root);
  root.remove();
});

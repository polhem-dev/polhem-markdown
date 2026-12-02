// Tests of the copy of polhem-markdown.js on a small stand-in for the DOM: the text a selection copies as, as the Avalonia
// viewer's copy gives it (polhem-dev/polhem-markdown#171).
import { test } from "node:test";
import assert from "node:assert/strict";

const ELEMENT = 1, TEXT = 3;
const FILTER_ACCEPT = 1, FILTER_REJECT = 2, FILTER_SKIP = 3;

class FakeNode {
  constructor(nodeType) { this.nodeType = nodeType; this.parentNode = null; this.childNodes = []; }
  get parentElement() { return this.parentNode; }
  get lastChild() { return this.childNodes.at(-1) ?? null; }
}

class FakeText extends FakeNode {
  constructor(data) { super(TEXT); this.data = data; }
  get textContent() { return this.data; }
}

class FakeElement extends FakeNode {
  constructor(localName, attributes = {}, children = []) {
    super(ELEMENT);
    this.localName = localName;
    this.tagName = localName === "math" || localName === "annotation" ? localName : localName.toUpperCase();
    this.attributes = attributes;
    this.className = attributes.class ?? "";
    this.alt = attributes.alt;
    this.open = attributes.open ?? false;
    this.scrolled = 0;
    for (const child of children) this.append(child);
  }
  append(child) { child.parentNode = this; this.childNodes.push(child); }
  get isConnected() { return !this.detached; }
  contains(node) {
    for (let at = node; at; at = at.parentNode) if (at === this) return true;
    return false;
  }
  get textContent() { return this.childNodes.map(child => child.textContent).join(""); }
  // A selector list of tags, classes, and tags with one attribute value: what the find uses.
  matches(selectors) {
    return selectors.split(",").map(selector => selector.trim()).some(selector => {
      if (selector.startsWith(".")) return this.className.split(" ").includes(selector.slice(1));
      const attribute = /^(\w+)\[(\w+)=(\w+)\]$/.exec(selector);
      if (attribute) return this.localName === attribute[1] && this.attributes[attribute[2]] === attribute[3];
      return this.localName === selector;
    });
  }
  closest(selector) {
    for (let element = this; element; element = element.parentNode) if (element.matches(selector)) return element;
    return null;
  }
  querySelector(selector) {
    for (const child of this.childNodes) {
      if (child.nodeType !== ELEMENT) continue;
      if (child.matches(selector)) return child;
      const found = child.querySelector(selector);
      if (found) return found;
    }
    return null;
  }
  scrollIntoView() { this.scrolled++; }
}

// A tree walker over the stand-in: depth first, with the filter's accept, skip and reject.
class FakeWalker {
  constructor(root, filter) { this.root = root; this.filter = filter; this.currentNode = root; }
  nextNode() {
    let node = this.currentNode;
    let descend = true;
    for (;;) {
      const next = descend && node.childNodes.length ? node.childNodes[0] : this.after(node);
      if (!next) return null;
      const verdict = this.filter.acceptNode(next);
      node = next;
      if (verdict === FILTER_ACCEPT) {
        this.currentNode = next;
        return next;
      }
      descend = verdict === FILTER_SKIP;
    }
  }
  after(node) {
    for (; node && node !== this.root; node = node.parentNode) {
      const siblings = node.parentNode.childNodes;
      const index = siblings.indexOf(node);
      if (index + 1 < siblings.length) return siblings[index + 1];
    }
    return null;
  }
}

// A range, which tells whether it touches a node by where its ends and the node fall in document order: each node is
// numbered as the walk enters and leaves it, and a point in a text node falls between the two.
class FakeRange {
  setStart(node, offset) { this.startContainer = node; this.startOffset = offset; }
  setEnd(node, offset) { this.endContainer = node; this.endOffset = offset; }
  setStartBefore(node) { this.setStart(node.parentNode, node.parentNode.childNodes.indexOf(node)); }
  setEndAfter(node) { this.setEnd(node.parentNode, node.parentNode.childNodes.indexOf(node) + 1); }
  selectNodeContents(node) { this.setStart(node, 0); this.setEnd(node, node.childNodes.length); }
  cloneContents() { return { html: "<p>copied</p>" }; }
  intersectsNode(node) {
    const [start, end] = node.nodeType === TEXT ? [node.enter + 0.1, node.enter + 0.9] : [node.enter, node.exit];
    return start < point(this.endContainer, this.endOffset) && end > point(this.startContainer, this.startOffset);
  }
}

function point(container, offset) {
  if (container.nodeType === TEXT) return container.enter + 0.1 + 0.8 * (container.data.length ? offset / container.data.length : 0);
  return offset < container.childNodes.length ? container.childNodes[offset].enter - 0.5 : container.exit - 0.5;
}

function number(root) {
  let counter = 0;
  const visit = node => {
    node.enter = counter++;
    for (const child of node.childNodes) visit(child);
    node.exit = counter++;
  };
  visit(root);
}

globalThis.Node = { ELEMENT_NODE: ELEMENT, TEXT_NODE: TEXT };
globalThis.NodeFilter = { SHOW_ELEMENT: 1, SHOW_TEXT: 4, FILTER_ACCEPT, FILTER_REJECT, FILTER_SKIP };
globalThis.document = {
  createTreeWalker: (root, _, filter) => new FakeWalker(root, filter),
  createRange: () => new FakeRange(),
};
globalThis.window = { addEventListener() {}, removeEventListener() {} };
const documentListeners = {};
Object.assign(globalThis.document, {
  addEventListener: (type, handler) => { (documentListeners[type] ||= []).push(handler); },
  createElement: () => ({ innerHTML: "", append(fragment) { this.innerHTML = fragment.html; } }),
});
// The page's one selection, which a test sets.
let selected = null;
globalThis.getSelection = () => ({
  get rangeCount() { return selected ? 1 : 0; },
  get isCollapsed() { return !selected; },
  getRangeAt: () => selected,
  removeAllRanges: () => { selected = null; },
  addRange: range => { selected = range; },
});
const clipboard = { text: null, refuse: false };
Object.defineProperty(globalThis, "navigator", {
  value: {
    platform: "Linux x86_64",
    clipboard: { writeText: async text => { if (clipboard.refuse) throw new Error("Refused."); clipboard.text = text; } },
  },
  configurable: true,
});
globalThis.Highlight = class { constructor(...ranges) { this.ranges = ranges; } };
const highlights = new Map();
globalThis.CSS = { highlights };
const viewer = await import("../../src/Polhem.Markdown.Blazor/wwwroot/polhem-markdown.js");

const el = (name, attributes, ...children) => new FakeElement(name, attributes, children);
const text = data => new FakeText(data);

// A viewer's root: a heading, a paragraph with a badge, emphasis, a line break and an inline formula, a nested list, a
// table, an alert with its title, a code block with its language and copy button, and a display formula.
function viewerRoot() {
  const root = el("div", { class: "pmd" },
    el("h1", {}, text("Order form")),
    el("p", {}, el("a", {}, el("img", { alt: "build passing" })), text(" It has "), el("em", {}, text("three")), text(" parts"),
      el("br", {}), text("and "), el("math", {}, el("semantics", {}, el("mi", {}, text("e")), el("annotation", {}, text("e^x"))))),
    el("ul", {}, el("li", {}, text("one"), el("ul", {}, el("li", {}, text("one a")))), el("li", {}, text("two"))),
    el("table", {}, el("tr", {}, el("th", {}, text("Field")), el("th", {}, text("Type"))),
      el("tr", {}, el("td", {}, text("no")), el("td", {}, text("String")))),
    el("div", { class: "pmd-alert" }, el("p", { class: "pmd-alert-title" }, text("Note")), el("p", {}, text("Saved later."))),
    el("div", { class: "pmd-code" }, el("span", { class: "pmd-code-lang" }, text("cs")), el("button", { class: "pmd-copy" }, text("Copy")),
      el("pre", {}, el("code", {}, text("a();\nb();")))),
    el("math", { display: "block" }, el("annotation", {}, text("x^2"))));
  number(root);
  return root;
}

function whole(root) {
  const range = new FakeRange();
  range.setStart(root, 0);
  range.setEnd(root, root.childNodes.length);
  return range;
}

test("A copy of everything gives the text block by block, an image as its alternative text and a formula as LaTeX", () => {
  const root = viewerRoot();

  assert.equal(viewer.textOfRange(root, whole(root)),
    "Order form\n\nbuild passing It has three parts\nand $e^x$\n\none\none a\ntwo\n\nField\tType\nno\tString\n\n"
    + "Saved later.\n\na();\nb();");
});

test("A selection that starts and ends inside text copies only that part, and an image it touches whole", () => {
  const root = viewerRoot();
  const paragraph = root.childNodes[1];
  const range = new FakeRange();
  range.setStart(paragraph.childNodes[1], 4);
  range.setEnd(paragraph.childNodes[2].childNodes[0], 3);

  assert.equal(viewer.textOfRange(root, range), "has thr");

  range.setStart(paragraph, 0);
  range.setEnd(paragraph.childNodes[1], 3);
  assert.equal(viewer.textOfRange(root, range), "build passing It");
});

test("A selection across two cells of a row is joined by a tab, and across two blocks by an empty line", () => {
  const root = viewerRoot();
  const rows = root.childNodes[3].childNodes;
  const range = new FakeRange();
  range.setStart(rows[0].childNodes[1].childNodes[0], 0);
  range.setEnd(rows[1].childNodes[1].childNodes[0], 3);
  assert.equal(viewer.textOfRange(root, range), "Type\nno\tStr");

  range.setStart(root.childNodes[0].childNodes[0], 6);
  range.setEnd(root.childNodes[1].childNodes[1], 3);
  assert.equal(viewer.textOfRange(root, range), "form\n\nbuild passing It");
});

// A copy event as the browser sends it to the document, with the data the page puts on the clipboard.
function copyEvent() {
  const data = {};
  const event = { clipboardData: { setData: (format, value) => { data[format] = value; } }, defaultPrevented: false };
  event.preventDefault = () => { event.defaultPrevented = true; };
  for (const handler of documentListeners.copy ?? []) handler(event);
  return { prevented: event.defaultPrevented, data };
}

test("A copy of a selection in a watched viewer is its text, with the selection's HTML beside it", () => {
  const root = viewerRoot();
  viewer.watchCopy(root);
  viewer.watchCopy(root);
  assert.equal(documentListeners.copy.length, 1);

  selected = whole(root);
  const { prevented, data } = copyEvent();

  assert.equal(prevented, true);
  assert.equal(data["text/plain"], viewer.textOfRange(root, whole(root)));
  assert.equal(data["text/html"], "<p>copied</p>");
});

test("A copy of a selection outside the viewer, or of none, is left to the browser, and a viewer gone is forgotten", () => {
  const root = viewerRoot(), other = viewerRoot();
  viewer.watchCopy(root);

  selected = whole(other);
  assert.equal(copyEvent().prevented, false);
  selected = null;
  assert.equal(copyEvent().prevented, false);
  assert.equal(viewer.selectedText(root), "");

  root.detached = true;
  selected = whole(root);
  assert.equal(copyEvent().prevented, false);
  root.detached = false;
});

test("Select all selects the viewer's text, and copy puts it on the clipboard unless the browser refuses", async () => {
  const root = viewerRoot();

  viewer.selectAll(root);
  assert.equal(selected.startContainer, root);
  assert.equal(viewer.selectedText(root).startsWith("Order form"), true);

  assert.equal(await viewer.copy(root), true);
  assert.equal(clipboard.text, viewer.selectedText(root));

  clipboard.refuse = true;
  assert.equal(await viewer.copy(root), false);
  clipboard.refuse = false;

  selected = null;
  assert.equal(await viewer.copy(root), false);
});

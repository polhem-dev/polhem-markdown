// Tests of the toolbar's row in polhem-markdown-editor.js: the buttons that do not fit leave it for a menu at its end,
// which lists them and runs them. Run by `node --test tests/js`.
import { test, beforeEach, mock } from "node:test";
import assert from "node:assert/strict";
import { FakeRoot, FakeComponent, FakeResizeObserver, FakeMutationObserver } from "./fake-dom.mjs";

Object.defineProperty(globalThis, "navigator", { value: { platform: "Linux x86_64" }, configurable: true });
globalThis.ResizeObserver = FakeResizeObserver;
globalThis.MutationObserver = FakeMutationObserver;
globalThis.requestAnimationFrame = () => 0;
globalThis.getComputedStyle = () => ({ paddingTop: "8px" });
const listeners = {};
globalThis.document = {
  createElement: tag => new Element(tag),
  addEventListener: (type, handler) => { (listeners[type] ||= new Set()).add(handler); },
  removeEventListener: (type, handler) => { listeners[type]?.delete(handler); },
};
const editor = await import("../../src/Polhem.Markdown.Blazor/wwwroot/polhem-markdown-editor.js");

beforeEach(() => {
  for (const type in listeners) listeners[type].clear();
  mock.method(Date, "now", () => 1_000_000);
});

// An element of the toolbar. Laid out in a row: its left edge is the widths of the shown elements before it.
class Element {
  constructor(tag, { className = "", width = 0, attributes = {} } = {}) {
    this.tagName = tag.toUpperCase();
    this.className = className;
    this.width = width;
    this.attributes = { ...attributes };
    this.children = [];
    this.parent = null;
    this.hidden = false;
    this.disabled = false;
    this.tabIndex = -1;
    this.style = {};
    this.textContent = "";
    this.classList = { contains: name => this.className.split(" ").includes(name) };
  }

  get offsetWidth() { return this.hidden ? 0 : this.width; }

  get offsetLeft() {
    let left = 0;
    for (const sibling of this.parent.children) {
      if (sibling === this) return left;
      if (!sibling.hidden && !sibling.hasAttribute("data-pmd-overflow") && sibling.tagName !== "DIV") left += sibling.width;
    }
    return left;
  }

  getAttribute(name) { return this.attributes[name] ?? null; }
  setAttribute(name, value) { this.attributes[name] = String(value); }
  removeAttribute(name) { delete this.attributes[name]; }
  hasAttribute(name) { return name in this.attributes; }
  append(...nodes) { for (const node of nodes) { node.parent = this; this.children.push(node); } }
  replaceChildren(...nodes) { this.children = []; this.append(...nodes); }
  cloneNode() { return new Element(this.tagName); }
  contains(node) { return node === this || this.children.some(child => child.contains(node)); }
  focus() { root.focused = this; }

  querySelector(selector) {
    if (selector === "svg") return this.children.find(child => child.tagName === "SVG") ?? null;
    if (selector === ".pmd-editor-more") return this.children.find(child => child.classList.contains("pmd-editor-more")) ?? null;
    if (selector === ".pmd-editor-menu") return this.children.find(child => child.classList.contains("pmd-editor-menu")) ?? null;
    return null;
  }

  querySelectorAll(selector) {
    if (selector === ":scope > button[data-pmd-overflow]") return this.children.filter(child => child.tagName === "BUTTON" && child.hasAttribute("data-pmd-overflow"));
    return [];
  }

  closest(selector) {
    if (selector === "button") return this.tagName === "BUTTON" ? this : null;
    if (selector === ".pmd-editor-menu > button") return this.tagName === "BUTTON" && this.parent?.classList.contains("pmd-editor-menu") ? this : null;
    if (selector === ".pmd-editor-toolbar > button") return this.tagName === "BUTTON" && this.parent?.classList.contains("pmd-editor-toolbar") ? this : null;
    if (selector === ".pmd-editor-menu") return this.classList.contains("pmd-editor-menu") ? this : this.parent?.closest(selector) ?? null;
    return null;
  }

  click(detail = 1) {
    const press = root.dispatch("mousedown", { target: this });
    root.dispatch("click", { target: this, detail });
    return press.defaultPrevented;
  }

  key(key) {
    return root.dispatch("keydown", { target: this, key });
  }
}

let root, component, toolbar;

// A toolbar of Bold, Italic | Undo, Redo, 30 wide each, with the separator 10 wide and the "more" button 30.
function start(width) {
  root = new FakeRoot("a word");
  component = new FakeComponent();
  toolbar = new Element("div", { className: "pmd-editor-toolbar" });
  toolbar.clientWidth = width;
  const button = item => {
    const element = new Element("button", { className: "pmd-editor-button", width: 30, attributes: { "data-pmd-item": item, "aria-label": item + " label" } });
    element.append(new Element("svg"));
    return element;
  };
  const more = new Element("button", { className: "pmd-editor-button pmd-editor-more", width: 30, attributes: { "aria-expanded": "false" } });
  more.hidden = true;
  const menu = new Element("div", { className: "pmd-editor-menu" });
  menu.hidden = true;
  toolbar.append(button("Bold"), button("Italic"), new Element("span", { className: "pmd-editor-separator", width: 10 }),
    button("Undo"), button("Redo"), more, menu);
  toolbar.children[0].tabIndex = 0;
  const querySelector = root.querySelector.bind(root);
  root.querySelector = selector => {
    if (selector === ".pmd-editor-toolbar") return toolbar;
    const item = /data-pmd-item=(\w+)/.exec(selector);
    if (item) return toolbar.children.find(child => child.getAttribute("data-pmd-item") === item[1]) ?? null;
    return querySelector(selector);
  };
  root.querySelectorAll = selector => selector === ".pmd-editor-toolbar > button" ? toolbar.children.filter(child => child.tagName === "BUTTON") : [];
  editor.init(root, component, "a word", ["", "pmd-sx-marker"]);
  return { more, menu };
}

const overflowed = () => toolbar.children.filter(child => child.hasAttribute("data-pmd-overflow")).map(child => child.getAttribute("data-pmd-item") ?? "separator");

function resize(width) {
  toolbar.clientWidth = width;
  FakeResizeObserver.last.callback();
}

test("a toolbar that fits shows every button and no button for a menu", () => {
  const { more } = start(200);

  assert.deepEqual(overflowed(), []);
  assert.equal(more.hidden, true);
});

test("the buttons that do not fit leave the row from the end, with a separator left last, for the button at its end", () => {
  const { more } = start(100);

  // 100 wide less the 30 of the "more" button leaves room for Bold, Italic and the separator; the separator goes too.
  assert.deepEqual(overflowed(), ["separator", "Undo", "Redo"]);
  assert.equal(more.hidden, false);

  resize(200);
  assert.deepEqual(overflowed(), []);
  assert.equal(more.hidden, true);
});

test("the tab stop moves to the button for the menu when its button leaves the row, and back", () => {
  const { more } = start(40);

  assert.deepEqual(overflowed(), ["Bold", "Italic", "separator", "Undo", "Redo"]);
  assert.equal(more.tabIndex, 0);
  assert.equal(toolbar.children[0].tabIndex, -1);

  resize(200);
  assert.equal(more.tabIndex, -1);
  assert.equal(toolbar.children[0].tabIndex, 0);
});

test("the menu lists the buttons left out, with their labels and states, and runs the one chosen", async () => {
  const { more, menu } = start(100);
  root.textarea.setSelectionRange(2, 6);
  root.textarea.type("!");

  assert.equal(more.click(), true);

  assert.equal(menu.hidden, false);
  assert.equal(more.getAttribute("aria-expanded"), "true");
  assert.deepEqual(menu.children.map(entry => [entry.getAttribute("data-pmd-item"), entry.children[1].textContent, entry.disabled]),
    [["Undo", "Undo label", false], ["Redo", "Redo label", true]]);
  assert.equal(menu.children[0].getAttribute("role"), "menuitem");

  // Choosing Undo keeps the selection in the text, undoes, and closes the menu.
  assert.equal(menu.children[0].click(), true);
  assert.equal(root.textarea.value, "a word");
  assert.equal(menu.hidden, true);
  assert.equal(more.getAttribute("aria-expanded"), "false");
  assert.equal(root.textarea.focused, true);
});

test("from the keyboard the menu opens on its first entry, the arrow keys move in it, and Escape goes back", () => {
  const { more, menu } = start(40);

  more.key("ArrowDown");
  assert.equal(menu.hidden, false);
  assert.equal(root.focused.getAttribute("data-pmd-item"), "Bold");

  root.focused.key("ArrowDown");
  assert.equal(root.focused.getAttribute("data-pmd-item"), "Italic");
  root.focused.key("ArrowUp");
  root.focused.key("ArrowUp");
  // Redo, disabled with nothing to redo, and Undo, with nothing to undo, are passed over.
  assert.equal(root.focused.getAttribute("data-pmd-item"), "Italic");

  root.focused.key("Escape");
  assert.equal(menu.hidden, true);
  assert.equal(root.focused, more);
});

test("a press outside the menu, or a new width, closes it", () => {
  const { more, menu } = start(100);
  more.click();

  for (const handler of [...listeners.mousedown]) handler({ target: new Element("p") });
  assert.equal(menu.hidden, true);

  more.click();
  resize(90);
  assert.equal(menu.hidden, true);
  assert.equal(listeners.mousedown.size, 0);
});

// Just enough of a page for polhem-markdown-editor.js to run under Node's test runner: a textarea, the layer behind it,
// and the element that holds both. The module's behaviour in real browsers is checked by hand and by the scripts the
// pull requests describe; these fakes check its logic.

export class FakeTextarea {
  constructor(value) {
    this.value = value;
    this.selectionStart = value.length;
    this.selectionEnd = value.length;
    this.readOnly = false;
    this.scrollTop = 0;
    this.scrollLeft = 0;
    this.offsetWidth = 400;
    this.offsetHeight = 300;
    this.clientWidth = 400;
    this.clientHeight = 300;
    this.focused = false;
    this.listeners = {};
  }

  addEventListener(type, handler) {
    (this.listeners[type] ||= []).push(handler);
  }

  dispatch(type, properties = {}) {
    const event = { type, cancelable: true, defaultPrevented: false, ...properties };
    event.preventDefault = () => { event.defaultPrevented = true; };
    for (const handler of this.listeners[type] || []) handler(event);
    return event;
  }

  setSelectionRange(start, end) {
    this.selectionStart = start;
    this.selectionEnd = end;
  }

  setRangeText(text, start, end) {
    this.value = this.value.slice(0, start) + text + this.value.slice(end);
    this.selectionStart = this.selectionEnd = start + text.length;
  }

  focus(options) {
    this.focused = true;
    this.focusOptions = options;
  }

  // What the browser does when the user types `text` over the selection: the value changes, then `input` fires, unless
  // the page cancels `beforeinput`.
  type(text, inputType = "insertText") {
    if (this.dispatch("beforeinput", { inputType, data: text }).defaultPrevented) return;
    this.setRangeText(text, this.selectionStart, this.selectionEnd);
    this.dispatch("input", { inputType, data: text });
  }

  // Backspace with nothing selected.
  backspace() {
    this.dispatch("beforeinput", { inputType: "deleteContentBackward" });
    const at = this.selectionStart;
    this.setRangeText("", at - 1, at);
    this.dispatch("input", { inputType: "deleteContentBackward" });
  }

  key(key, modifiers = {}) {
    return this.dispatch("keydown", { key, ctrlKey: false, metaKey: false, shiftKey: false, altKey: false, isComposing: false, ...modifiers });
  }
}

class FakeLine {
  constructor(parent, html) {
    this.parent = parent;
    this.html = html;
  }

  get textContent() {
    return unescape(this.html.replace(/<[^>]+>/g, ""));
  }

  // The line's text as one text node, which knows its line, for a fake range to measure.
  get childNodes() {
    return [{ nodeType: 3, data: this.textContent, line: this }];
  }

  // Lines are 20 high unless the layer says otherwise, as a wrapped line is, start below the layer's padding of 8, and
  // move up as the layer scrolls.
  getBoundingClientRect() {
    const lines = this.parent.children, index = lines.indexOf(this);
    let top = 8;
    for (let at = 0; at < index; at++) top += this.parent.heightOf(at);
    top -= this.parent.scrollTop;
    return { top, height: this.parent.heightOf(index), bottom: top + this.parent.heightOf(index) };
  }

  remove() {
    this.parent.children.splice(this.parent.children.indexOf(this), 1);
  }

  insertAdjacentHTML(position, html) {
    if (position !== "beforebegin") throw new Error("Not faked: " + position);
    this.parent.children.splice(this.parent.children.indexOf(this), 0, ...this.parent.parse(html));
  }
}

// A style that records what is set on it, custom properties included, and compares as a plain object.
function fakeStyle() {
  const style = {};
  Object.defineProperty(style, "setProperty", { value: (name, value) => { style[name] = value; } });
  return style;
}

export class FakeLayer {
  constructor() {
    this.children = [];
    this.style = fakeStyle();
    this.scrollTop = 0;
    this.scrollLeft = 0;
    this.heights = {};
  }

  heightOf(index) {
    return this.heights[index] ?? 20;
  }

  getBoundingClientRect() {
    return { top: 0, height: 300, bottom: 300 };
  }

  // The module writes each line as `<span><span>…\n</span></span>`, and a line holds no other line break.
  parse(html) {
    return html.split("\n</span></span>").slice(0, -1).map(line => new FakeLine(this, line.replace(/^<span><span>/, "") + "\n"));
  }

  insertAdjacentHTML(position, html) {
    if (position !== "beforeend") throw new Error("Not faked: " + position);
    this.children.push(...this.parse(html));
  }

  get textContent() {
    return this.children.map(line => line.textContent).join("");
  }
}

// A toolbar button as the component renders it: its item, its tooltips, and whether it is enabled and a tab stop.
export class FakeButton {
  constructor(root, item) {
    this.root = root;
    this.attributes = { "data-pmd-item": item, "data-pmd-title-mac": item + " (mac)" };
    this.title = item + " (pc)";
    this.disabled = item === "Undo" || item === "Redo";
    this.tabIndex = item === "Bold" ? 0 : -1;
    this.classList = { contains: () => false };
  }

  getAttribute(name) {
    return this.attributes[name] ?? null;
  }

  hasAttribute(name) {
    return name in this.attributes;
  }

  // A toolbar button matches the toolbar's selectors, not those of its menu's entries.
  closest(selector) {
    return selector === "button" || selector.startsWith(".pmd-editor-toolbar") ? this : null;
  }

  focus() {
    this.root.focused = this;
  }

  // What the browser sends for a click: the press, which a page may cancel, then the click.
  click() {
    const press = this.root.dispatch("mousedown", { target: this });
    const click = this.root.dispatch("click", { target: this });
    return { pressPrevented: press.defaultPrevented, click };
  }

  key(key) {
    return this.root.dispatch("keydown", { target: this, key });
  }
}

export class FakeRoot {
  // `items` are the toolbar's buttons, by MarkdownToolbarItem name; none renders no toolbar.
  constructor(text, items = []) {
    this.textarea = new FakeTextarea(text);
    this.layer = new FakeLayer();
    this.classes = new Set();
    this.classList = { add: name => this.classes.add(name) };
    this.style = fakeStyle();
    this.listeners = {};
    this.buttons = items.map(item => new FakeButton(this, item));
    this.body = { className: "pmd-editor-body" };
    this.textarea.parentElement = this.body;
    this.focused = null;
  }

  addEventListener(type, handler) {
    (this.listeners[type] ||= []).push(handler);
  }

  dispatch(type, properties = {}) {
    const event = { type, cancelable: true, defaultPrevented: false, ...properties };
    event.preventDefault = () => { event.defaultPrevented = true; };
    for (const handler of this.listeners[type] || []) handler(event);
    return event;
  }

  button(item) {
    return this.buttons.find(button => button.getAttribute("data-pmd-item") === item);
  }

  querySelector(selector) {
    if (selector === "textarea") return this.textarea;
    if (selector === "pre") return this.layer;
    return this.querySelectorAll(selector)[0] ?? null;
  }

  // The toolbar's buttons, all of them, those with a Mac tooltip, or the one of an item.
  querySelectorAll(selector) {
    if (!selector.includes("button")) return [];
    const item = /data-pmd-item=(\w+)/.exec(selector);
    return item ? this.buttons.filter(button => button.getAttribute("data-pmd-item") === item[1]) : this.buttons;
  }
}

// The component's side: records what it is sent, and answers commands with `answer`, which a test sets. The answer is
// held until the test calls `release`, as a slow connection would hold it.
export class FakeComponent {
  constructor() {
    this.calls = [];
    this.answer = () => null;
    this.held = [];
  }

  invokeMethodAsync(method, ...args) {
    this.calls.push({ method, args });
    if (method !== "Command") return Promise.resolve();
    return new Promise((resolve, reject) => this.held.push({ args, resolve, reject }));
  }

  // Answers the commands asked so far; `fail` makes their calls fail instead.
  async release(fail = false) {
    while (this.held.length) {
      const { args, resolve, reject } = this.held.shift();
      fail ? reject(new Error("The circuit is gone.")) : resolve(this.answer(...args));
      await new Promise(done => setTimeout(done, 0));
    }
  }

  get edits() {
    return this.calls.filter(call => call.method === "ApplyEdit");
  }

  get commands() {
    return this.calls.filter(call => call.method === "Command").map(call => call.args);
  }

  // The text the component would hold after the edits sent so far.
  textFrom(initial) {
    let text = initial;
    for (const { args: [, start, removed, inserted] } of this.edits) text = text.slice(0, start) + inserted + text.slice(start + removed);
    return text;
  }
}

export class FakeMutationObserver {
  static last = null;

  constructor(callback) {
    this.callback = callback;
    FakeMutationObserver.last = this;
  }

  observe(target, options) {
    this.target = target;
    this.options = options;
  }

  disconnect() {
    this.target = null;
  }
}

export class FakeResizeObserver {
  static last = null;

  constructor(callback) {
    this.callback = callback;
    this.observing = false;
    FakeResizeObserver.last = this;
  }

  observe() {
    this.observing = true;
  }

  disconnect() {
    this.observing = false;
  }
}

function unescape(text) {
  return text.replace(/&lt;/g, "<").replace(/&gt;/g, ">").replace(/&amp;/g, "&");
}

// A patch in the format of SyntaxSpanPatch.cs, as the bytes the component sends.
export function patchBytes(at, removed, delta, spans) {
  const numbers = new Int32Array([at, removed, delta, ...spans.flat()]);
  return new Uint8Array(numbers.buffer);
}

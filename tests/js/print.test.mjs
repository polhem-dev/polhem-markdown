// Tests of printing the Blazor viewer alone in polhem-markdown.js (polhem-dev/polhem-markdown#189): which elements are
// marked for the print, that lazy images are loaded first, and that the marks go once the print is over. The page is a
// fake with just enough for the module; what browsers print is checked by hand.
import { test } from "node:test";
import assert from "node:assert/strict";

// Only the selectors the module uses: `img`, and a list of attribute names.
function matches(element, selector) {
  if (selector === "img") return element.localName === "img";
  return [...selector.matchAll(/\[([a-z-]+)\]/g)].some(match => element.hasAttribute(match[1]));
}

class Element {
  constructor(name, children = []) {
    this.localName = name;
    this.attributes = new Map();
    this.parentElement = null;
    this.children = [];
    for (const child of children) this.append(child);
  }
  append(child) { child.parentElement = this; child.ownerDocument = this.ownerDocument; this.children.push(child); }
  setAttribute(name, value) { this.attributes.set(name, value); }
  removeAttribute(name) { this.attributes.delete(name); }
  hasAttribute(name) { return this.attributes.has(name); }
  *all() { for (const child of this.children) { yield child; yield* child.all(); } }
  querySelectorAll(selector) { return [...this.all()].filter(element => matches(element, selector)); }
}

class Image extends Element {
  constructor({ complete = true, loading = "lazy" } = {}) {
    super("img");
    this.complete = complete;
    this.loading = loading;
    this.listeners = {};
  }
  addEventListener(type, handler) { (this.listeners[type] ||= []).push(handler); }
  fire(type) { this.complete = true; for (const handler of this.listeners[type] || []) handler({ type }); }
}

function page(viewerChildren = []) {
  const view = {
    listeners: {},
    printed: 0,
    addEventListener(type, handler, options) { (this.listeners[type] ||= []).push({ handler, once: options?.once }); },
    fire(type) {
      const due = this.listeners[type] || [];
      this.listeners[type] = due.filter(entry => !entry.once);
      for (const entry of due) entry.handler({ type });
    },
    timers: [],
    setTimeout(callback) { this.timers.push(callback); },
    runTimers() { const due = this.timers; this.timers = []; for (const callback of due) callback(); },
    print() { this.printed++; },
  };
  const document = { defaultView: view };
  const html = new Element("html");
  html.ownerDocument = document;
  document.documentElement = html;
  document.querySelectorAll = selector => [html, ...html.all()].filter(element => matches(element, selector));
  const body = new Element("body");
  html.append(body);
  const header = new Element("header");
  const main = new Element("main");
  body.append(header);
  body.append(main);
  const viewer = new Element("div");
  main.append(viewer);
  for (const child of viewerChildren) viewer.append(child);
  const footer = new Element("footer");
  body.append(footer);
  return { document, view, html, body, header, main, viewer, footer };
}

const { print, markForPrint, unmarkForPrint } = await import("../../src/Polhem.Markdown.Blazor/wwwroot/polhem-markdown.js");

test("the page, the viewer and what holds it are marked, and nothing beside them", () => {
  const { document, html, body, header, main, viewer, footer } = page();

  markForPrint(viewer);

  assert.ok(html.hasAttribute("data-pmd-printing"));
  assert.ok(viewer.hasAttribute("data-pmd-print-root"));
  assert.ok(main.hasAttribute("data-pmd-print-path"));
  assert.ok(body.hasAttribute("data-pmd-print-path"));
  assert.ok(!header.hasAttribute("data-pmd-print-path"));
  assert.ok(!footer.hasAttribute("data-pmd-print-path"));

  unmarkForPrint(document);

  for (const element of [html, body, main, viewer]) assert.equal(element.attributes.size, 0);
});

test("printing a second viewer drops the marks of the first", () => {
  const { main, viewer } = page();
  const other = new Element("div");
  main.append(other);

  markForPrint(viewer);
  markForPrint(other);

  assert.ok(!viewer.hasAttribute("data-pmd-print-root"));
  assert.ok(other.hasAttribute("data-pmd-print-root"));
});

test("the dialog opens after the call returns, and the marks go when the print is over", async () => {
  const { view, html, viewer } = page();

  await print(viewer);

  assert.equal(view.printed, 0);
  view.runTimers();
  assert.equal(view.printed, 1);
  assert.ok(viewer.hasAttribute("data-pmd-print-root"));

  view.fire("afterprint");

  assert.ok(!viewer.hasAttribute("data-pmd-print-root"));
  assert.ok(!html.hasAttribute("data-pmd-printing"));
});

test("lazy images are loaded before the page is marked, and a broken one is not waited on", async () => {
  const loaded = new Image(), waiting = new Image({ complete: false }), broken = new Image({ complete: false });
  const { view, viewer } = page([loaded, waiting, broken]);

  const printing = print(viewer);
  await Promise.resolve();

  assert.equal(waiting.loading, "eager");
  assert.equal(loaded.loading, "eager");
  assert.ok(!viewer.hasAttribute("data-pmd-print-root"));

  waiting.fire("load");
  broken.fire("error");
  await printing;

  assert.ok(viewer.hasAttribute("data-pmd-print-root"));
  view.runTimers();
  assert.equal(view.printed, 1);
});

test("an image that never loads is waited on only until the time runs out", async () => {
  const stuck = new Image({ complete: false });
  const { view, viewer } = page([stuck]);

  const printing = print(viewer);
  await Promise.resolve();
  assert.ok(!viewer.hasAttribute("data-pmd-print-root"));

  view.runTimers();
  await printing;

  assert.ok(viewer.hasAttribute("data-pmd-print-root"));
  view.runTimers();
  assert.equal(view.printed, 1);
});

# ADR-003: Mermaid diagrams are drawn by Mermaider, as SVG both viewers show

## Status

**Accepted (2026-12-02)**

Decided in [#179](https://github.com/polhem-dev/polhem-markdown/issues/179). It replaces the flowchart and sequence
diagram layouts this repository wrote itself for 0.2.0.

## Context

Until now, `Polhem.Markdown` parsed and laid out two diagram types, flowcharts and sequence diagrams, into shapes of
its own, which each viewer drew. Any other type, and any statement outside a small subset, showed as code. Markdown
from AI replies and READMEs uses many more types: class, state and ER diagrams, Gantt and pie charts, mindmaps.
Writing each type's layout is a project of its own.

[Mermaider](https://github.com/nullean/mermaider) (MIT) parses and lays out Mermaid in .NET, with no browser and no
script, and returns SVG. It is AOT and trim compatible, reads untrusted input under resource limits (input length,
element count, recursion depth, output length, a time budget), throws only its documented exceptions, escapes the
diagram's text, and drops references to other documents. It brings two packages: `Sugiyama`, its layout engine, and
`Microsoft.Extensions.ObjectPool`.

Its SVG cannot be shown as it is:

- It sets its colors as custom properties in a `style` element and the root's `style` attribute. A `style` element in
  a page applies to the whole page, and the page's own custom properties, such as a theme's `--muted`, would reach the
  diagram.
- Its colors are `color-mix()` expressions. Svg.Skia, which the Avalonia viewer draws SVG with, does not evaluate them,
  and every box mixed with one comes out black.
- Svg.Skia can be crashed by hostile SVG ([ADR-001](adr-001-svg-from-trusted-hosts.md)).

## Decision

- **`Polhem.Markdown` depends on Mermaider.** The core draws the diagram, so both viewers show the same drawing and
  fall back to code for the same blocks. Mermaider parses in strict mode: a statement it does not read makes the whole
  block show as code rather than a diagram that silently lacks part of it. `MARKDOWN9001` and `DependencyGateTests`
  list Mermaider and what it brings.
- **The model carries SVG.** `DiagramSvg.FromMermaider` rewrites Mermaider's output into SVG with no `style` element or
  attribute: custom properties are expanded down to three, `--bg`, `--fg` and `--accent`, and style rules become
  presentation attributes. It accepts only the elements Mermaider draws with, no `href` or event attribute, and
  `url()` only to an element of the same SVG; anything else shows as code. So what reaches Svg.Skia is SVG this
  repository checked, not SVG from a third party, and ADR-001 does not apply to it.
- **Blazor writes the SVG into the page.** The viewer's stylesheet sets the three properties: `--bg` from
  `--pmd-diagram-bg` (the page's `Canvas` by default), `--fg` from the text color and `--accent` from `--pmd-link`.
- **Avalonia resolves the colors and draws a bitmap.** It puts in the theme's background, the viewer's foreground and
  link colors, evaluates each `color-mix(in srgb, …)` itself, and draws with Svg.Skia at twice the size, with external
  resources disabled. It draws again when one of those colors or the theme changes.
- **No drop shadows.** Mermaider's shadows are SVG filters, which Svg.Skia draws differently from browsers; both
  viewers draw without them.

## Consequences

- Every type Mermaider reads is drawn, in both viewers, in the viewer's colors.
- A diagram Mermaider cannot read shows as code, including statements it does not support yet, such as `click` and
  circle or cross edge ends (`--o`, `--x`).
- Mermaider's output form is a dependency. A change to it shows as a test failure: a diagram of every type is drawn in
  the core and each viewer, and the tests fail if a style, a script, an unexpanded property, or an unevaluated
  `color-mix()` is left.
- Diagrams cannot be found with the viewers' find, as before: their text is drawn, not part of the text the viewers
  search.

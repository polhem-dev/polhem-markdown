# Architecture decision records (ADR)

← Back to the [maintainer documents](../README.md)

An ADR records **the context and the reasons at the time a decision was made**. It is the main source for
understanding why the design is the way it is.

> An ADR is not rewritten as the implementation evolves. When a decision is overturned, it is marked "Superseded" and
> points to the new ADR. When the implementation details drift but the decision still holds, an "Implementation
> evolution" section is added at the end and the original text is kept.

The decisions that shaped these packages before this folder existed, on the model, the safety policy and the viewers,
are recorded in polhem-dev/polhem#529 and in this repository's issues.

| # | Decision | Status |
|---|----------|--------|
| [001](adr-001-svg-from-trusted-hosts.md) | The Avalonia viewer draws SVG images only from trusted hosts | ✅ Accepted |
| [002](adr-002-math-one-structure-two-layouts.md) | Math is parsed once and laid out by each viewer | ✅ Accepted |
| [003](adr-003-mermaid-diagrams-by-mermaider.md) | Mermaid diagrams are drawn by Mermaider, as SVG both viewers show | ✅ Accepted |

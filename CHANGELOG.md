# Changelog

**English** | [繁體中文](CHANGELOG.zh-TW.md)

Notable changes to the Polhem.Markdown packages, a few lines per version. From 0.2.0, each version links to its release
notes under [`docs/en/changelogs/`](docs/en/changelogs/), which describe every change in full and, for each change in
behaviour, who it affects and what to do. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and versions follow [Semantic Versioning](https://semver.org/).

## [Unreleased]

## [0.15.0] - 2026-12-16

Details: [docs/en/changelogs/0.15.0.md](docs/en/changelogs/0.15.0.md)

- The Avalonia `MarkdownEditor` expands and shrinks the selection along the structure of the text: `ExpandSelection`
  grows it to the word, the sentence, the paragraph with all its lines, each block around it, each section and the whole
  text, and `ShrinkSelection` goes back. The keys are Shift+Alt+Right and Left, or Ctrl+Shift+Cmd+Right and Left on macOS
  (polhem-dev/polhem-markdown#229).

## [0.14.2] - 2026-12-16

Details: [docs/en/changelogs/0.14.2.md](docs/en/changelogs/0.14.2.md)

- The table of contents of the Avalonia `MarkdownReader` draws a heading's emoji sequences in the colour emoji font, as
  the viewer does. On Windows a keycap such as 1️⃣ was drawn as a boxed digit (polhem-dev/polhem-markdown#230).

## [0.14.1] - 2026-12-15

Details: [docs/en/changelogs/0.14.1.md](docs/en/changelogs/0.14.1.md)

- The Avalonia `MarkdownEditor` keeps the text that follows Cmd or Ctrl pressed alone, such as the emoji the macOS picker
  inserts after Ctrl+Cmd+Space. It dropped that text as if a shortcut had typed it (polhem-dev/polhem-markdown#226).

## [0.14.0] - 2026-12-15

Details: [docs/en/changelogs/0.14.0.md](docs/en/changelogs/0.14.0.md)

- The Avalonia `MarkdownViewer` can lay a text out as an application chooses: `BlockSpacing` sets the space between
  blocks as a multiple of the font size, `HeadingScale` the size of each heading level, and `ShowHeadingRules` draws a
  rule below level 1 and 2 headings. The defaults keep the layout of 0.13.1 (polhem-dev/polhem-markdown#223).

## [0.13.1] - 2026-12-15

Details: [docs/en/changelogs/0.13.1.md](docs/en/changelogs/0.13.1.md)

- In a browser, the Avalonia `MarkdownViewer` draws SVG images from trusted hosts again, such as the badges of
  `img.shields.io` and `sonarcloud.io`. Each showed its alternative text there, because the viewer drew an SVG on a
  thread of its own, which WebAssembly without threads cannot start (polhem-dev/polhem-markdown#221).

## [0.13.0] - 2026-12-14

Details: [docs/en/changelogs/0.13.0.md](docs/en/changelogs/0.13.0.md)

- `MarkdownReader.TextMaxWidth`, in both the Avalonia and the Blazor reader, is the width of the text itself, without
  the 16 pixels the reader keeps on either side, as `MarkdownEditor.TextMaxWidth` is for the editor's text. At the same
  value the reader's text is 32 pixels wider than before (polhem-dev/polhem-markdown#217).
- The space around the reader's text can be set: `MarkdownReader.TextPadding` in Avalonia and
  `--pmd-reader-text-padding` in Blazor. By default the reader leaves 20 pixels above the text, not 8, so the first
  line is no longer pressed against the top.

## [0.12.2] - 2026-12-14

Details: [docs/en/changelogs/0.12.2.md](docs/en/changelogs/0.12.2.md)

- In a browser on a Mac, the Avalonia `MarkdownEditor` takes Cmd for select all, undo, copy, cut and paste, as the
  platform's key settings say. Only the Ctrl keys worked there, because AvaloniaEdit picks its keys from the operating
  system (polhem-dev/polhem-markdown#214).

## [0.12.1] - 2026-12-13

Details: [docs/en/changelogs/0.12.1.md](docs/en/changelogs/0.12.1.md)

- The editing keys of `MarkdownEditor`, such as Backspace, Enter, the arrows and Ctrl+Z, work again after the editor
  itself is given the focus, as by `Focus()` when an app switches to editing. They did nothing until the text was
  clicked or tapped, which an app on a phone or tablet with a hardware keyboard hit every time
  (polhem-dev/polhem-markdown#211).

## [0.12.0] - 2026-12-11

Details: [docs/en/changelogs/0.12.0.md](docs/en/changelogs/0.12.0.md)

- `MarkdownReader` has `CanPinOutline`, true by default, on both the Avalonia and the Blazor reader. Set to false where
  there is no room for a column beside the text, as on a phone, it takes the pin away and lets the table of contents
  slide out from the rail, while `OutlinePinned` keeps its value (polhem-dev/polhem-markdown#208).

## [0.11.1] - 2026-12-10

Details: [docs/en/changelogs/0.11.1.md](docs/en/changelogs/0.11.1.md)

- `MarkdownEditor` works with the input methods of iOS. Typing at the end of a line with Zhuyin or another input method
  that composes text no longer crashes the app, and the text being composed is shown underlined at the caret until it
  is committed (polhem-dev/polhem-markdown#201).
- `MarkdownEditor` works in an app that is trimmed, such as an Avalonia.Browser app, without a `TrimmerRootAssembly`
  item of its own. The package now keeps the compiled AvaloniaEdit templates it loads; before, a trimmed app failed at
  start with "No precompiled XAML found for avares://AvaloniaEdit/Themes/Base.xaml" (polhem-dev/polhem-markdown#200).
- `Polhem.Markdown.Blazor` needs `Microsoft.AspNetCore.Components.Web` 10.0.16 or later, the first version without the
  ASP.NET Core denial of service vulnerability GHSA-rqwp-67g9-2w53; it used to accept 10.0.1. A server app takes these
  components from the ASP.NET Core shared framework instead, so it needs the 10.0.16 runtime.

## [0.11.0] - 2026-12-05

Details: [docs/en/changelogs/0.11.0.md](docs/en/changelogs/0.11.0.md)

- Front matter can be shown and read. `MarkdownOptions.ShowFrontMatter` (off by default) shows the YAML or TOML block
  at the top of a text in both viewers and in `MarkdownHtml`: the title, a byline with the date, authors and tags, and
  the other fields behind a *More* toggle (`FrontMatterMoreLabel`). `MarkdownFrontMatter.Read` reads the fields without
  rendering, and `ToPage` titles a page with the `title` field. TOML front matter (`+++`) is now recognized: hidden by
  default where it used to show as a paragraph, and colored as code in `MarkdownEditor`. New CSS variable:
  `--pmd-tag-bg` (#195).

## [0.10.0] - 2026-12-04

Details: [docs/en/changelogs/0.10.0.md](docs/en/changelogs/0.10.0.md)

- `MarkdownHtml.ToPageAsync` and `ToFragmentAsync` read images through an asynchronous function, such as from files or
  the web, a few at a time, before writing the HTML; a host no longer writes the HTML twice to collect the sources
  first (#187).
- The Blazor viewer prints well, and the browser's print dialog saves it as PDF: `polhem-markdown.css` leaves out the
  buttons on code and tables, wraps code and tables to the paper's width and avoids page breaks inside code, diagrams,
  formulas, table rows and images, and `MarkdownViewer.PrintAsync` prints the viewer without the rest of the page. The
  HTML from `MarkdownHtml.ToPage` takes the same print rules (#189).
- `MarkdownPdf.WriteAsync` in `Polhem.Markdown.Avalonia` writes a text as a PDF that looks as the Avalonia viewer
  shows it, with searchable text: code blocks and tables wrap to the paper, pages end between lines, table rows and
  blocks, web links can be clicked and `#` links go to their heading's page. `MarkdownPdfOptions` sets the paper
  (`MarkdownPdfPaper.A4`, `Letter`), margins, title, author, fonts and image loader. The package now references
  `Avalonia.Skia` (#188).

## [0.9.1] - 2026-12-04

Details: [docs/en/changelogs/0.9.1.md](docs/en/changelogs/0.9.1.md)

- In the Avalonia viewer and editor, emoji sequences such as `1️⃣` or `❤️` are drawn at normal weight in bold text and
  headings. Skia's PDF backend left them out of a PDF when they were made bold by the drawing (#184).

## [0.9.0] - 2026-12-02

Details: [docs/en/changelogs/0.9.0.md](docs/en/changelogs/0.9.0.md)

- The Blazor viewer can hold back images by address and load them later, as the Avalonia viewer can:
  `ImageRequestFilter` decides for each source, `HeldBackImages` and `OnHeldBackImagesChanged` tell the host which were
  held back, and `ReloadHeldBackImagesAsync` loads them, rendering only their blocks again (#170).
- Copying from the Blazor viewer gives the same text as the Avalonia viewer: an image is its alternative text and an
  inline formula its LaTeX, where browsers copied nothing and loose symbols, and lists and tables are separated as on
  Avalonia. `SelectAllAsync`, `CopyAsync` and `GetSelectedTextAsync` serve a host's own Edit menu (#171).
- The Blazor editor has find and replace, as the Avalonia editor does: Ctrl+F (⌘F) opens a find bar over the text and
  Ctrl+H (⌥⌘F) adds a row to replace, with options for case, whole words and regular expressions, and a host finds,
  replaces and opens the bar from code (`FindAsync`, `ReplaceCurrentMatchAsync`, `ReplaceAllMatchesAsync`,
  `OpenFindAsync`, `OpenReplaceAsync`, `CloseFindAsync`). `HandleFindShortcuts = false` leaves the keys to the browser
  (#164).
- The Blazor editor has `CutAsync`, `CopyAsync`, `PasteAsync` and `SelectAllAsync` for a host's own Edit menu, and
  `CaretOffset`. Copying or cutting with nothing selected now takes the caret's whole line, keys included, as in the
  Avalonia editor (#165).
- The Blazor editor's toolbar stays on one row: the buttons that do not fit go into a menu at its end, as in the Avalonia
  editor (`ToolbarMoreLabel`), instead of wrapping onto a second row. `--pmd-popup-background` sets the background of
  the menu and of the find bar (#166).
- A range mark in the Blazor editor can color the text itself (`MarkdownRangeMarkStyle.Foreground`), as in the Avalonia
  editor (#167).
- The Blazor editor has `LineSpacing`, `TextMaxWidth` and `LineNumbersPadding`, as the Avalonia editor does, for a
  line height in multiples of the font's natural one, a centred text column with the line numbers beside it, and the
  space after the numbers. Unset, they keep today's layout; `--pmd-editor-line-height`, `--pmd-editor-text-width` and
  `--pmd-line-number-gap` set them from a theme (#168).
- The Blazor editor can show its text in a proportional font, set with `--pmd-editor-font`: it detects such a font and
  draws bold with a heavier outline and italic upright, so the colors stay lined up with the text typed under them.
  Code takes the same font, as a textarea has only one; the line numbers keep digits of one width, and
  `--pmd-line-number-font` sets their font (#169).
- Mermaid diagrams are drawn by [Mermaider](https://github.com/nullean/mermaider), a new dependency of
  `Polhem.Markdown`: every type it reads (class, state, ER, Gantt, pie, mindmap and more) is drawn, not only flowcharts
  and sequence diagrams, and a statement it does not read, such as `click`, makes the block show as code in both
  viewers. Diagrams take the viewer's text and link colors; on Blazor, `--pmd-diagram-bg` sets the background they are
  drawn against, and boxes no longer cast a shadow (#179).

## [0.8.0] - 2026-12-02

Details: [docs/en/changelogs/0.8.0.md](docs/en/changelogs/0.8.0.md)

- A table wider than the viewer shows a button at the top right corner of the part in view that opens the whole table over the window or
  page, where it scrolls both ways (`ExpandTables`, on by default; `ExpandTableLabel` translates the button). Table cells
  in the Blazor viewer now keep their text on one line, as the Avalonia viewer's do, so a wide table scrolls sideways
  instead of breaking its words (#157).
- Typing a Markdown marker (`*`, `_`, `` ` ``, `~`, `[` or `(`) over a selection in either editor wraps the selection in
  it and keeps it selected, so `*` twice makes it bold. With nothing selected, and for text an input method composes,
  typing is unchanged (#155).
- Pasting an address (`http`, `https` or `mailto`) over a selection on one line in either editor makes the selection a
  link to it, `[selection](address)`, in one step to undo; any other text is pasted as usual (#154).
- In a pipe table, Tab and Shift+Tab in either editor move to the next and the previous cell and align the table, with
  wide characters counted as two columns; Tab in the last cell adds a row. `FormatTable` (`FormatTableAsync` on Blazor)
  aligns the table the caret is in from a host's own command (#156).

## [0.7.3] - 2026-11-30

Details: [docs/en/changelogs/0.7.3.md](docs/en/changelogs/0.7.3.md)

- The Avalonia viewer no longer reads a `file` image whose path escapes its leading slashes (`file:///%5Chost/share/a.png`)
  and so names a network share on Windows; it decides from the resolved path, before looking at the file. It also no
  longer opens a `file` link to a share itself when the host leaves the link unhandled (#147).
- A block formula in the Avalonia viewer is drawn again in the new text colour when the theme or the viewer's foreground
  changes, instead of keeping the old one (#148).
- An unchecked task box is drawn in the text colour, faded, rather than in the rule colour, so it stands out from the
  background by at least 3:1 in light and dark themes, in both viewers (#149).

## [0.7.2] - 2026-11-30

Details: [docs/en/changelogs/0.7.2.md](docs/en/changelogs/0.7.2.md)

- The pin of the reader's table of contents shows only its icon while pinned, with no filled square behind it, in
  both the Avalonia and the Blazor reader.

## [0.7.1] - 2026-11-30

Details: [docs/en/changelogs/0.7.1.md](docs/en/changelogs/0.7.1.md)

- The Avalonia viewer draws SonarCloud badges (`sonarcloud.io`) by default: the host is in `TrustedSvgHosts`.

## [0.7.0] - 2026-11-30

Details: [docs/en/changelogs/0.7.0.md](docs/en/changelogs/0.7.0.md)

- The Avalonia viewer can hold back images by address and load them later, as a mail client does:
  `ImageRequestFilter` decides for each source and redirect, `HeldBackImages` and `HeldBackImagesChanged` tell the host
  which were held back, and `ReloadHeldBackImages` loads them without fetching again the images already shown.

## [0.6.1] - 2026-11-30

Details: [docs/en/changelogs/0.6.1.md](docs/en/changelogs/0.6.1.md)

- `MarkdownOptions.AllowedImageHosts` lets images load only from listed hosts, in both viewers and `MarkdownHtml`; the
  Avalonia viewer's loader follows a redirect only to an allowed address.
- The Avalonia viewer has public `SelectAll`, `SelectedText` and `CopyAsync`, for a host's Edit menu.

## [0.6.0] - 2026-11-30

Details: [docs/en/changelogs/0.6.0.md](docs/en/changelogs/0.6.0.md)

- The Blazor `MarkdownEditor` reads and sets the selection, replaces ranges as one step to undo, marks ranges, tells
  where a range is on the screen, and previews a replacement before making it (`PreviewReplaceAsync`).
- The Avalonia editor previews a replacement before making it (`PreviewReplace`), and a range mark can color the text
  (`MarkdownRangeMarkStyle.Foreground`).
- The Avalonia editor takes line spacing, a centred text column and a font for code (`LineSpacing`, `TextMaxWidth`,
  `MonospaceFontFamily`), and its line numbers keep a monospaced font and a gap before the text.
- The Avalonia editor's toolbar stays on one row, with a menu for the buttons that do not fit.
- The Avalonia editor has `Cut`, `Copy`, `PasteAsync` and `SelectAll`, redoes on Cmd+Shift+Z on macOS, moves to the
  document's ends by key, and a key with Cmd or Ctrl that nothing takes types nothing.
- The Avalonia editor and viewer draw emoji sequences such as `1️⃣` whole in the emoji font.

## [0.5.0] - 2026-11-28

Details: [docs/en/changelogs/0.5.0.md](docs/en/changelogs/0.5.0.md)

- The Avalonia `MarkdownEditor` reads and sets the selection, and replaces one range or several as one step to undo
  (`Replace`, `MarkdownReplacement`).
- The Avalonia editor draws a host's marks over ranges of the source (`AddMark`), and tells where a range is on the
  screen (`GetTextBounds`, `ViewChanged`).
- The Avalonia editor finds and replaces in the source, with case, whole-word and regular-expression options. Ctrl+F
  (⌘F) opens this bar instead of AvaloniaEdit's search panel. The Blazor editor has none of these yet.
- Both viewers take a host's own buttons on code blocks (`CodeBlockActions`).
- `MarkdownHtml` writes a text as a standalone HTML page or fragment under the viewers' safety policy, styled with the
  same `--pmd-*` variables.

## [0.4.1] - 2026-11-27

Details: [docs/en/changelogs/0.4.1.md](docs/en/changelogs/0.4.1.md)

- `IsStreaming` completes the text after display math written on one line (`$$x = 1$$`). 0.4.0 took that line for the
  start of a math block that never closed, so a link, image, emphasis or table header row after it showed its Markdown
  while the reply arrived.

## [0.4.0] - 2026-11-26

Details: [docs/en/changelogs/0.4.0.md](docs/en/changelogs/0.4.0.md)

- `MarkdownReader`, in both packages, scrolls a viewer in a centred column with a table of contents along its edge,
  which slides out over the text or is pinned beside it. Both viewers list the text's headings (`Headings`) and scroll
  to one (`ScrollToHeading`, `ScrollToHeadingAsync`).
- Finding text: a find bar on Avalonia (Ctrl+F, ⌘F), and the same find API on both viewers.
- Images open at full size to zoom and pan (`ZoomImages`), with a button that saves the original file.
- Both viewers show a reply that is still arriving as it will look once complete (`IsStreaming`), and the Blazor
  viewer renders only the blocks a change affects.
- The Avalonia viewer selects and copies text across blocks, and tells screen readers what each part of the text is.
  A paragraph without links is no longer a Tab stop.

## [0.3.1] - 2026-11-25

Details: [docs/en/changelogs/0.3.1.md](docs/en/changelogs/0.3.1.md)

- `Polhem.Markdown.Blazor` is marked trim and AOT compatible, and is checked under trimming in a Blazor WebAssembly
  app. An app that trims only the assemblies marked trimmable (`TrimMode=partial`) now trims this one too.

## [0.3.0] - 2026-11-25

Details: [docs/en/changelogs/0.3.0.md](docs/en/changelogs/0.3.0.md)

- `Polhem.Markdown.Blazor` adds `MarkdownEditor`, a Markdown source editor in a native textarea, colored as the viewers
  read the text, with formats, list keys and its own undo, and kept in step with the viewer.
- Both editors show a toolbar (`ShowToolbar`, on by default; `ToolbarLabels` replaces its English labels), and the
  Blazor editor has line numbers (`ShowLineNumbers`) as the Avalonia one does.
- `MarkdownFormat` adds `Image`, `Table` and `HorizontalRule`; the editors add a heading cycle (`CycleHeading`).
- The Blazor `MarkdownViewer` maps between source offsets and its scroll position, and reports a command-click as a
  request for the source.
- The Avalonia editor's toolbar is a new row for applications that upgrade, and Tab passes the editor itself by.

## [0.2.1] - 2026-11-24

Details: [docs/en/changelogs/0.2.1.md](docs/en/changelogs/0.2.1.md)

- `Polhem.Markdown.Avalonia` no longer exports the `CompiledAvaloniaXaml.!XamlLoader` and
  `CompiledAvaloniaXaml.!AvaloniaResources` types that 0.2.0 exported.

## [0.2.0] - 2026-11-24

Details: [docs/en/changelogs/0.2.0.md](docs/en/changelogs/0.2.0.md)

- Both viewers render Mermaid diagrams, highlighted code, images, math, footnotes, GitHub alerts, strikethrough, task
  lists, emoji shortcodes and links to headings, and turn README-style raw HTML into nodes through an allowlist.
- Relative links and images resolve against `MarkdownOptions.BaseUri`.
- `Polhem.Markdown.Avalonia` adds `MarkdownEditor`, a Markdown source editor with formatting commands
  (`Polhem.Markdown.MarkdownFormat`), and the viewer can be kept in step with it.
- `MarkdownViewer.CjkFontFamily` keeps bold CJK text bold in the Avalonia viewer.
- `Polhem.Markdown.Avalonia` depends on `Svg.Skia` and `Avalonia.AvaloniaEdit`.
- Images load by default, and allowed raw HTML renders instead of showing as text.
- Deeply nested inline syntax no longer overflows the stack and ends the application.

## [0.1.0] - 2026-11-21

### Added

- `Polhem.Markdown` parses Markdown with Markdig into the model the viewers render: headings, paragraphs, emphasis,
  inline code, links, lists, code blocks, quotes, tables and rules. Raw HTML shows as text, images as their alternative
  text, and only links with an allowed scheme stay clickable (`MarkdownOptions.AllowedLinkSchemes`, by default `http`,
  `https` and `mailto`).
- `Polhem.Markdown.Avalonia` adds `MarkdownViewer`, a control that shows a Markdown text with selectable text,
  clickable links (the bubbling `LinkActivated` event), code blocks with a copy button, and tables. It rebuilds only the
  blocks whose source changed.
- `Polhem.Markdown.Blazor` adds `MarkdownViewer`, a component that renders a Markdown text as semantic HTML, with
  `OnLinkActivated` for links, code blocks with a copy button, and a stylesheet set through `--pmd-*` CSS variables.

[Unreleased]: https://github.com/polhem-dev/polhem-markdown/compare/v0.14.0...HEAD
[0.14.0]: https://github.com/polhem-dev/polhem-markdown/compare/v0.13.1...v0.14.0
[0.13.1]: https://github.com/polhem-dev/polhem-markdown/compare/v0.13.0...v0.13.1
[0.13.0]: https://github.com/polhem-dev/polhem-markdown/compare/v0.12.2...v0.13.0
[0.12.2]: https://github.com/polhem-dev/polhem-markdown/compare/v0.12.1...v0.12.2
[0.12.1]: https://github.com/polhem-dev/polhem-markdown/compare/v0.12.0...v0.12.1
[0.12.0]: https://github.com/polhem-dev/polhem-markdown/compare/v0.11.1...v0.12.0
[0.11.1]: https://github.com/polhem-dev/polhem-markdown/compare/v0.11.0...v0.11.1
[0.11.0]: https://github.com/polhem-dev/polhem-markdown/compare/v0.10.0...v0.11.0
[0.10.0]: https://github.com/polhem-dev/polhem-markdown/compare/v0.9.1...v0.10.0
[0.9.1]: https://github.com/polhem-dev/polhem-markdown/compare/v0.9.0...v0.9.1
[0.9.0]: https://github.com/polhem-dev/polhem-markdown/compare/v0.8.0...v0.9.0
[0.8.0]: https://github.com/polhem-dev/polhem-markdown/compare/v0.7.3...v0.8.0
[0.7.3]: https://github.com/polhem-dev/polhem-markdown/compare/v0.7.2...v0.7.3
[0.7.2]: https://github.com/polhem-dev/polhem-markdown/compare/v0.7.1...v0.7.2
[0.7.1]: https://github.com/polhem-dev/polhem-markdown/compare/v0.7.0...v0.7.1
[0.7.0]: https://github.com/polhem-dev/polhem-markdown/compare/v0.6.1...v0.7.0
[0.6.1]: https://github.com/polhem-dev/polhem-markdown/compare/v0.6.0...v0.6.1
[0.6.0]: https://github.com/polhem-dev/polhem-markdown/compare/v0.5.0...v0.6.0
[0.5.0]: https://github.com/polhem-dev/polhem-markdown/compare/v0.4.1...v0.5.0
[0.4.1]: https://github.com/polhem-dev/polhem-markdown/compare/v0.4.0...v0.4.1
[0.4.0]: https://github.com/polhem-dev/polhem-markdown/compare/v0.3.1...v0.4.0
[0.3.1]: https://github.com/polhem-dev/polhem-markdown/compare/v0.3.0...v0.3.1
[0.3.0]: https://github.com/polhem-dev/polhem-markdown/compare/v0.2.1...v0.3.0
[0.2.1]: https://github.com/polhem-dev/polhem-markdown/compare/v0.2.0...v0.2.1
[0.2.0]: https://github.com/polhem-dev/polhem-markdown/compare/v0.1.0...v0.2.0
[0.1.0]: https://github.com/polhem-dev/polhem-markdown/releases/tag/v0.1.0

# Polhem.Markdown.Blazor

A Markdown viewer component that renders semantic HTML styled with CSS variables, a reader component that adds a
table of contents around it, and a Markdown source editor component, for Blazor. The viewer renders the same model as `Polhem.Markdown.Avalonia`, so a Blazor and an Avalonia
front end show the same text the same way.

![The same reply in the Blazor viewer and the Avalonia viewer](https://raw.githubusercontent.com/polhem-dev/polhem-markdown/main/docs/images/viewer-hero.png)

Link the stylesheet in the host page:

```html
<link rel="stylesheet" href="_content/Polhem.Markdown.Blazor/polhem-markdown.css" />
```

## MarkdownViewer

Shows Markdown: GitHub Flavored Markdown, highlighted code, math as MathML, Mermaid diagrams as SVG and the HTML that
README files use, all drawn without a script. Raw HTML is never added as markup, and only links and images with an
allowed scheme become links and images.

```razor
@using Polhem.Markdown
@using Polhem.Markdown.Blazor
@inject NavigationManager Navigation

<MarkdownViewer Markdown="@reply" Options="options" OnLinkActivated="OpenLink" />

@code {
    private string reply = "# Hello";

    // Resolve relative links and images against the document's address.
    private readonly MarkdownOptions options = new() { BaseUri = new Uri("https://example.com/docs/") };

    // With OnLinkActivated set, a click does not navigate; without it, the link opens in a new tab.
    private void OpenLink(MarkdownLinkActivatedEventArgs e) => Navigation.NavigateTo(e.Uri.ToString());
}
```

The viewer inherits the font and the text color of the page. The other colors and fonts are CSS variables; their list
and defaults are at the top of `polhem-markdown.css`:

```css
.pmd {
  --pmd-link: #0969da;
  --pmd-code-font: "JetBrains Mono", monospace;
}
```

The layout of the text is set the same way, as the Avalonia viewer's `BlockSpacing` and `HeadingScale` set it.
`--pmd-block-spacing` is the space between top-level blocks (8 pixels by default), a length worked out where it is
set, so `1em` set on `.pmd` is the viewer's font size before a heading too; `--pmd-h1-size` to
`--pmd-h6-size` the size of each heading level (by default 1.5em, 1.3em, 1.15em, 1em, 1em and 1em). `ShowHeadingRules`
draws a rule in `--pmd-rule` below level 1 and 2 headings. For GitHub's proportions:

```css
.pmd {
  --pmd-block-spacing: 1em;
  --pmd-h1-size: 2em;
  --pmd-h2-size: 1.5em;
  --pmd-h3-size: 1.25em;
  --pmd-h5-size: 0.875em;
  --pmd-h6-size: 0.85em;
}
```

```razor
<MarkdownViewer Markdown="@text" ShowHeadingRules="true" />
```

Or put the viewer in a `MarkdownReader`, below, which shows the table of contents itself.

To show a reply while it arrives, set the text again as it grows. Only the blocks that changed are rebuilt. Set
`IsStreaming` while it arrives, and the syntax its last block leaves open shows as it will once the reply is complete:
emphasis and code spans are closed, a link shows as its text until its address ends, an image or a tag still being
typed waits, and a table's header row shows as a table. Clear it when the reply ends, and the text shows exactly as
written.

```razor
<MarkdownViewer Markdown="@reply" IsStreaming="@arriving" />
```

The browser's own find (Ctrl+F, or Find in Page on a phone) works on the viewer's text. To search from a host's own
controls, `FindAsync` highlights every match and goes to the first, opening a closed section around it, and
`FindNextAsync`, `FindPreviousAsync` and `ClearFindAsync` go on from there; `FindMatchCount` and `CurrentFindMatch`
tell where. A match runs across emphasis and links, and finds an image by its alternative text and a formula by its
LaTeX, as on Avalonia. The highlights are `--pmd-find` and `--pmd-find-current`, drawn with the browser's CSS Custom
Highlight API, so a page shows the matches of one viewer at a time. Some browsers' own find does not look inside a
closed `<details>`; `FindAsync` does.

A table wider than the viewer scrolls sideways and shows a button at the top right corner of the part in view that opens
the whole table in a dialog over the page, where it scrolls both ways; Escape, the close button or a click beside the
table closes it. Whether a table fits is measured in the browser, so the script module loads once the text has a table,
and a viewer rendered statically shows no button. Set `ExpandTables` to `false` to leave the button out, and
`ExpandTableLabel` to translate its name. The dialog's backdrop is `--pmd-zoom-backdrop` and the sheet the table is on
`--pmd-outline-bg`. Table cells keep their text on one line, as in the Avalonia viewer.

With `MarkdownOptions.ShowFrontMatter` set, the front matter of a post shows at the top: its title, a line with the
date, authors and tags, and the other fields behind a *More* toggle, which `FrontMatterMoreLabel` translates. Its text
can be selected and copied, and `FindAsync` passes over it. The tags take `--pmd-tag-bg`, which is `--pmd-code-bg`
unless set, and the line under the block `--pmd-rule`.

Copying from the viewer gives the text the Avalonia viewer's copy gives, which the browsers' own copy does not: an image
is its alternative text and an inline formula its LaTeX between dollars, items of a list and rows of a table are on lines
of their own with a tab between cells, and other blocks are apart by an empty line. The browser's HTML of the selection
stays on the clipboard beside it. A host's own Edit menu or context menu calls `SelectAllAsync` and `CopyAsync`, and
`GetSelectedTextAsync` gives the text a copy would.

Set `ZoomImages` to open an image at full size over the page with a click or Enter, in a dialog where the wheel, a
pinch or + and - zoom it, a drag pans it, a double click switches between fitting the window and the image's own
size, and Escape or a click beside it closes it. An image inside a link opens the link instead. With
`OnImageActivated` set, the host shows the image its own way and the viewer opens nothing. The dialog's backdrop is
`--pmd-zoom-backdrop`.

The dialog's toolbar, at its top right, has a close button and a save button, which downloads the image's original
file. When the image's server does not let the page read it, the image opens in a new tab instead, where the browser
saves it. With `OnImageSaveRequested` set, the host saves the image its own way.

```razor
<MarkdownViewer Markdown="@reply" ZoomImages="true" />
```

To hold back images until the user agrees, as a mail client does with images from other sites, set
`ImageRequestFilter`. It is asked once for each image source the options allow, theme sources included, and an image it
refuses shows its alternative text, with nothing on the page that would request it. `HeldBackImages` lists the sources
held back, and `OnHeldBackImagesChanged` reports a change, so the host can show a bar; once the user agrees,
`ReloadHeldBackImagesAsync` asks the filter again and renders only the blocks of the images held back. The browser
follows an image's redirects itself, so the filter sees only the address the text names:

```razor
<MarkdownViewer @ref="viewer" Markdown="@document" ImageRequestFilter="Allow"
                OnHeldBackImagesChanged="sources => heldBack = sources.Count" />

@code {
    private bool allowAll;
    private bool Allow(Uri source) => allowAll || source.Host == documentHost;
    private Task LoadImages() { allowAll = true; return viewer.ReloadHeldBackImagesAsync(); }
}
```

`CodeBlockActions` adds a host's own buttons to code blocks, before the copy button, such as "Insert at cursor" or
"Run". Each receives the block's code and its language, and runs on the renderer's dispatcher in WebAssembly and on the
server alike. A button shows its label, or with `IconPath` an icon (SVG path data in a 24 by 24 box) with the label as
its tooltip and accessible name; the buttons are styled as the copy button, from the same variables. `IsVisible`
chooses the blocks that show it; when its answer depends on something else, call `RefreshCodeBlockActionsAsync` when
that changes. Keep the list in a field: a new list renders every code block again. The buttons are always shown, as the
copy button is, so they work on a touch screen.

```razor
<MarkdownViewer @ref="viewer" Markdown="@reply" CodeBlockActions="actions" />

@code {
    private MarkdownViewer? viewer;
    private IReadOnlyList<MarkdownCodeBlockAction>? actions;
    private string draft = "";

    protected override void OnInitialized() => actions =
    [
        new MarkdownCodeBlockAction("Insert into the draft", block =>
        {
            draft += block.Code;
            StateHasChanged();   // the action is a plain delegate, so the page renders itself again
        })
        {
            IsVisible = block => block.Language == "markdown",
        },
    ];
}
```

`Headings` lists the text's headings for a table of contents, `OnHeadingsChanged` reports a change in them, and
`ScrollToHeadingAsync` scrolls one to the top of the view and focuses it:

```razor
<MarkdownViewer @ref="viewer" Markdown="@reply" OnHeadingsChanged="h => headings = h"
                FirstVisibleSourceOffsetChanged="Follow" />

<nav>
    @foreach (var heading in headings)
    {
        <button class="@(heading == current ? "current" : "")"
                @onclick="() => viewer!.ScrollToHeadingAsync(heading.Id)">@heading.Text</button>
    }
</nav>

@code {
    private MarkdownViewer? viewer;
    private IReadOnlyList<MarkdownHeading> headings = [];
    private MarkdownHeading? current;

    // The section being read: the last heading that starts at or before the text at the top of the view.
    private void Follow(int offset) => current = headings.LastOrDefault(heading => heading.SourceOffset <= offset);
}
```

To print the text alone, or save it as PDF from the browser's print dialog, call `PrintAsync`. The rest of the page is
left out while it prints, and the stylesheet lays the viewer out for paper in any print: no buttons, code and tables
wrapped to the paper's width, and no page break inside a code block, diagram, formula, table row or image. The package
writes no PDF itself; the [main README](https://github.com/polhem-dev/polhem-markdown#printing-and-pdf-in-blazor) shows
how to offer the HTML page as a download too.

```razor
<button @onclick="() => viewer!.PrintAsync()">Print</button>
<MarkdownViewer @ref="viewer" Markdown="@reply" />
```

## MarkdownReader

A reading area for a viewer: it scrolls the viewer, keeps the text in a centred column (`TextMaxWidth`, 800 pixels by
default), and offers a table of contents. A narrow rail along its edge draws a short line for each heading and marks
the section being read. Pointing at the rail, or clicking it, slides the list of headings out over the text; the pin in
the list keeps it beside the text as a column, the text centring in the room that is left. Picking a heading scrolls
to it.

The viewer is the reader's child content and keeps its own parameters. The reader scrolls it and fills the height its
host gives it, so give it one, as with `height: 100%` in a box of a set height.

```razor
<div style="height: 80vh">
    <MarkdownReader @bind-OutlinePinned="pinned">
        <MarkdownViewer Markdown="@reply" ZoomImages="true" />
    </MarkdownReader>
</div>
```

Bind `OutlinePinned` to keep it pinned when the page renders again, and set `OutlineSide` to move the rail and the list
to the right. `OutlineLabel`, `PinOutlineLabel` and `UnpinOutlineLabel` translate the labels, and `--pmd-outline-bg` is
the list's background. `--pmd-reader-text-padding` is the space around the text, outside `TextMaxWidth`: 20 pixels
above, 16 on either side and 24 below by default.
Set `CanPinOutline` to false where there is no room for the column, as on a phone: the pin is not offered and the list
slides out from the rail, while `OutlinePinned` keeps its value for when it is true again.

## MarkdownEditor

Edits Markdown as source in a native `<textarea>`, colored the way the viewer reads it, with a toolbar, line numbers,
format commands and list keys. It works under interactive server, WebAssembly and auto rendering. Put a `MarkdownViewer` beside it for a live
preview:

![The editor with its toolbar and line numbers, beside the viewer showing the same text, in a browser](https://raw.githubusercontent.com/polhem-dev/polhem-markdown/main/docs/images/editor-blazor.png)

```razor
<div style="display: grid; grid-template-columns: 1fr 1fr; height: 30rem">
    <MarkdownEditor @ref="editor" @bind-Markdown="text" aria-label="Markdown source" />
    <MarkdownViewer Markdown="@text" />
</div>

@code {
    private MarkdownEditor editor = default!;
    private string text = "# Hello";

    // Toggles bold on the selection, as Ctrl+B or Command+B does.
    private Task Bold() => editor.ApplyFormatAsync(MarkdownFormat.Bold);

    // Lines up the pipe table the caret is in.
    private Task AlignTable() => editor.FormatTableAsync();
}
```

In a pipe table, Tab and Shift+Tab move to the next and the previous cell and select its text, and Tab in the last cell
adds a row. Each time the table is aligned: the cells are padded so the bars line up, and the delimiter row is drawn
again to the columns' widths with their alignment colons. A wide character, such as a Chinese one, counts as two columns,
so the table lines up in a monospaced font. Outside a list item and a table, Tab moves the focus on, as it does anywhere
on the page.

Typing a Markdown marker (`*`, `_`, `` ` ``, `~`, `[` or `(`) over a selection wraps the selection in it instead of
replacing it, and keeps it selected, so `*` twice makes it bold. With nothing selected the character is typed as usual,
and text an input method composes is never taken for a marker.

Shift+Alt+Right expands the selection along the structure of the text, and Shift+Alt+Left takes it back; on a Mac the
keys are Ctrl+Shift+Cmd+Right and Left, since Shift+Option with an arrow selects by word there. Each step grows it to
the next larger part that contains it: the word, the sentence, the paragraph with all its lines, each list, quote, code
block or table around it, each section, and the whole text. A host's menu calls `ExpandSelectionAsync` and
`ShrinkSelectionAsync`. Both work in a read-only editor, and shrinking does nothing once the selection has changed in
another way.

Pasting an address, such as `https://example.com`, over a selection on one line makes the selection a link to it,
`[selection](https://example.com)`, in one step to undo. Only an address with a scheme the viewer opens by default
(the default `MarkdownOptions.AllowedLinkSchemes`) does; any other text is pasted as usual.

The toolbar stays on one row: in a narrow editor the buttons that do not fit go, from the end, into a menu opened by a
button at the end of the row, labelled by `ToolbarMoreLabel` ("More"). The toolbar's labels are English; give your own,
or `null` to keep one. Set `ShowToolbar="false"` to lay out buttons of your own instead:

```razor
<MarkdownEditor @bind-Markdown="text" ToolbarLabels="Label" />

@code {
    private static string? Label(MarkdownToolbarItem item) => item switch
    {
        MarkdownToolbarItem.Bold => "粗體",
        MarkdownToolbarItem.Italic => "斜體",
        _ => null,
    };
}
```

A host that works on part of the text, such as a command that rewrites the selected paragraph, reads and sets the
selection and replaces ranges from code. Each replacement is one step to undo, and several ranges replaced together are
one step too, with their offsets in the text as it was before any of them. The text lives in the page, so the methods are
asynchronous: a replacement moves past what the user typed meanwhile, and is not made, answering `false`, when they typed
inside one of its ranges:

```razor
<MarkdownEditor @ref="editor" @bind-Markdown="text" SelectionChanged="StateHasChanged" />
<span>@editor?.SelectionLength selected</span>

@code {
    private async Task Rewrite()
    {
        var paragraph = editor.SelectedText;
        await editor.ReplaceAsync(editor.SelectionStart, editor.SelectionLength, "new text");    // one step to undo
        await editor.ReplaceAsync(
        [
            new MarkdownReplacement(0, 5, "Title"),
            new MarkdownReplacement(120, 0, "\n- added item"),
        ]);                                                                                     // both in one step
        await editor.SelectAsync(0, 5);                                                         // and scrolls it into view
    }
}
```

`CaretOffset` tells which end of the selection the caret is at. A host's own Edit menu or context menu calls `CutAsync`,
`CopyAsync`, `PasteAsync` and `SelectAllAsync`, which do what the keys do: copying or cutting with nothing selected
takes the caret's whole line, and an address pasted over a selection makes it a link. The browser lets a page use the
clipboard only in a secure context, and may ask the user before a page reads it, so the clipboard methods answer whether
they could.

A host that shows something about parts of the text marks ranges with a background, an underline, a strikethrough, or
a color for the text itself (`Foreground`, which takes the place of the syntax color), in a CSS color of its own. The marks move with the edits, a mark goes away when all of its text is deleted, and an owner key
clears one host's marks without touching others'. `GetTextBoundsAsync` tells where a range is, measured from the editor's
top left corner, or `null` while it is out of view, and `ViewChanged` tells when to ask again:

```csharp
var added = editor.AddMark(insertedAt, insertedLength, MarkdownRangeMarkStyle.Background, "#22a35a40", owner: this);
var box = await editor.GetTextBoundsAsync(added.Start, added.Length);    // MarkdownTextBounds, or null
editor.ClearMarks(this);                                                 // this host's marks only
```

A host that proposes a change, such as a rewrite from an assistant, shows it before making it with
`PreviewReplaceAsync`: the range is struck through and the new text follows it, until the host accepts or rejects the
preview. Accepting leaves one step to undo, which turns the range into the new text, and rejecting leaves none; edits the
user makes elsewhere meanwhile keep their own steps. The user cannot edit the new text while it is shown, and
`GetMarkdownWithoutPreview` gives the text without it, for a host that saves meanwhile:

```csharp
var preview = await editor.PreviewReplaceAsync(start, length, rewritten);
if (preview is not null)
{
    preview.PendingChanged += (_, _) => InvokeAsync(StateHasChanged);
    await preview.AcceptAsync();    // or RejectAsync
}
```

`--pmd-preview-removed` and `--pmd-preview-added` set its colors. The gallery in the repository shows a change this way,
with buttons under it to accept or reject it.

Ctrl+F (⌘F) opens a find bar over the top right of the text, and Ctrl+H (⌥⌘F) adds a row to replace the current match
or every match, each as one step to undo, as in the Avalonia editor. Its buttons match case, whole words and regular
expressions, whose replacements may refer to groups as `$1`; Enter and Shift+Enter go through the matches, and F3 and
Shift+F3 do in the text. The browser's own find does not search a textarea reliably, so the editor takes these keys;
`HandleFindShortcuts = false` leaves them to the browser, or to a host that opens the bar from its own menu.
`FindBarLabels` translates the bar, and `--pmd-find`, `--pmd-find-current` and `--pmd-popup-background` set its
colors:

```csharp
await editor.OpenFindAsync("order");                                    // the bar, with "order" found
var count = await editor.FindAsync(@"\bv(\d+)", MarkdownFindOptions.RegularExpression);
await editor.ReplaceAllMatchesAsync("version $1");                      // one step to undo
await editor.CloseFindAsync();
```

For prose, `LineSpacing` sets the height of a line as a multiple of the font's natural line height (about 1.25 reads
well), `TextMaxWidth` keeps the text in a centred column of that many pixels with the line numbers beside it, and
`LineNumbersPadding` sets the space between the numbers and the text, as on the Avalonia editor. Unset, the stylesheet's
layout stays; a theme sets the same through `--pmd-editor-line-height`, `--pmd-editor-text-width` and
`--pmd-line-number-gap`:

```razor
<MarkdownEditor @bind-Markdown="text" LineSpacing="1.25" TextMaxWidth="720" LineNumbersPadding="10" />
```

The editor's text is in `--pmd-code-font`, monospaced by default. A host that writes prose in a proportional font sets
`--pmd-editor-font`, and the line numbers keep digits of one width (`--pmd-line-number-font` sets their own font):

```css
.my-editor { --pmd-editor-font: Inter, "PingFang TC", sans-serif; }
```

The colors are drawn behind a textarea and must line up with its text, so with a proportional font bold is drawn with a
heavier outline and italic upright, and letters are not kerned. The editor tells a proportional font from a monospaced
one when it starts, when its size changes and once web fonts have loaded; set the font before the editor shows. A textarea draws all its
text in one font, so unlike the Avalonia editor's `MonospaceFontFamily`, inline code and code blocks take the same font
as the prose.

The editor fills the height its host gives it, and loads its own script module. The gallery in the repository keeps the
editor and the viewer scrolling together.

Each member's XML documentation has the details. The package is at 0.x: a minor version may still change the API. See
the [repository](https://github.com/polhem-dev/polhem-markdown).

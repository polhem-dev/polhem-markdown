# Polhem.Markdown.Avalonia

A Markdown viewer control, a reader control that adds a table of contents around it, a Markdown source editor
control, and PDF export for Avalonia. The viewer renders the same model as
`Polhem.Markdown.Blazor`, so an Avalonia and a Blazor front end show the same text the same way.

![The same reply in the Blazor viewer and the Avalonia viewer](https://raw.githubusercontent.com/polhem-dev/polhem-markdown/main/docs/images/viewer-hero.png)

## MarkdownViewer

Shows Markdown: GitHub Flavored Markdown, highlighted code, math, Mermaid diagrams and the HTML that README files use.
Raw HTML is never passed on, and only links and images with an allowed scheme open or load.

```xml
<Window xmlns:md="using:Polhem.Markdown.Avalonia">
  <md:MarkdownViewer Markdown="{Binding Reply}" LinkActivated="OnLinkActivated" />
</Window>
```

```csharp
// Without a handler that marks it handled, the viewer asks the operating system to open the link.
private void OnLinkActivated(object? sender, MarkdownLinkActivatedEventArgs e)
{
    OpenInApp(e.Uri);
    e.Handled = true;
}

// Resolve relative links and images against the document's address, and allow file images.
viewer.Options = new MarkdownOptions
{
    BaseUri = new Uri("https://example.com/docs/"),
    AllowedImageSchemes = { "file" },
};
```

Set `CjkFontFamily` when the text has Chinese, Japanese or Korean, so bold CJK text keeps its weight
([AvaloniaUI/Avalonia#18199](https://github.com/AvaloniaUI/Avalonia/issues/18199)):

```xml
<md:MarkdownViewer Markdown="{Binding Reply}"
                   CjkFontFamily="PingFang TC, Microsoft JhengHei UI, Noto Sans CJK TC" />
```

Three properties set the layout of the text. `BlockSpacing` is the space between blocks as a multiple of the font
size (by default 8 pixels at any size), `HeadingScale` the size of each heading level from 1 to 6 as a multiple of the
font size (by default 1.5, 1.3, 1.15, 1, 1 and 1), and `ShowHeadingRules` draws a rule in `RuleBrush` below level 1 and
2 headings. For GitHub's proportions:

```csharp
viewer.BlockSpacing = 1;
viewer.HeadingScale = [2, 1.5, 1.25, 1, 0.875, 0.85];
viewer.ShowHeadingRules = true;
```

Text can be selected as in a browser: a drag runs from one block into the next, and scrolls the nearest scroll viewer
when it reaches its edge. Shift-click extends the selection, Ctrl+A (Cmd+A) selects the whole text, and Ctrl+C
(Cmd+C) copies it as plain text, with an empty line between blocks, a line break between list items and table rows,
and a tab between table cells. The text of a closed `<details>` section is left out.

`Headings` lists the text's headings for a table of contents, `HeadingsChanged` reports a change in them, and
`ScrollToHeading` scrolls one to the top of the view:

```csharp
outline.ItemsSource = viewer.Headings;   // each with Level, Text, Id and SourceOffset
viewer.HeadingsChanged += (_, _) => outline.ItemsSource = viewer.Headings;
outline.SelectionChanged += (_, _) =>
{
    if (outline.SelectedItem is MarkdownHeading heading)
    {
        viewer.ScrollToHeading(heading.Id);
    }
};
```

To mark the section being read, take the last heading whose `SourceOffset` is at or before `GetSourceOffset` at the
top of the view.

Or put the viewer in a `MarkdownReader`, below, which shows the table of contents itself.

To show a reply while it arrives, set the text again as it grows. Only the blocks that changed are rebuilt. Set
`IsStreaming` while it arrives, and the syntax its last block leaves open shows as it will once the reply is complete:
emphasis and code spans are closed, a link shows as its text until its address ends, an image or a tag still being
typed waits, and a table's header row shows as a table. Clear it when the reply ends, and the text shows exactly as
written.

```csharp
viewer.IsStreaming = true;
await foreach (var token in reply)
{
    text += token;
    viewer.Markdown = text;
}
viewer.IsStreaming = false;
```

Ctrl+F (⌘F on macOS) in the viewer opens a find bar at the top right of the view, which highlights every match and
goes through them with Enter, Shift+Enter, F3 and Shift+F3; Escape closes it. A match runs across emphasis and links,
and finds an image by its alternative text and a formula by its LaTeX. On a phone or a tablet, or from a host's own
toolbar or menu, open it with the API, which also finds without the bar. A `MarkdownReader` puts a search button at
the top of its rail.

```csharp
viewer.OpenFind();                    // the find bar, with the focus in it
var count = viewer.Find("order");     // highlights the matches and goes to the first
viewer.FindNext();                    // FindPrevious, FindMatchCount, CurrentFindMatch, CloseFind
```

`FindMatchBrush` and `FindCurrentMatchBrush` color the highlights, and `FindBarLabels` translates the bar's labels.

Ctrl+A and Ctrl+C (⌘A and ⌘C) select all of the viewer's text and copy the selection. A host whose Edit menu takes those
keys calls `SelectAll` and `CopyAsync` from it instead, which do the same; `SelectedText` is what they copy, with images
and formulas as text.

A table wider than the viewer scrolls sideways and shows a button at the top right corner of the part in view that opens
the whole table over the window, where it scrolls both ways; Escape, the close button or a click beside the table closes
it. A link in the open table raises `LinkActivated` on the viewer, as one in the text does. Set `ExpandTables` to
`false` to leave the button out, and `ExpandTableLabel` to translate its name.

With `MarkdownOptions.ShowFrontMatter` set, the front matter of a post shows at the top: its title, a line with the
date, authors and tags, and the other fields behind a *More* toggle, which `FrontMatterMoreLabel` translates. Its text
can be selected, and find passes over it. The tags take `CodeBackground`, the line under the block `RuleBrush`.

Set `ZoomImages` to open an image at full size over the window with a click or Enter, where the wheel, a pinch or
+ and - zoom it, a drag pans it, a double click switches between fitting the window and the image's own size, and
Escape or a click beside it closes it. An image inside a link opens the link instead. To show images your own way,
handle `ImageActivated`:

```csharp
viewer.ZoomImages = true;
viewer.ImageActivated += (_, e) =>
{
    ShowInMyViewer(e.Uri, e.AlternativeText);
    e.Handled = true;   // the viewer opens nothing
};
```

The open image has a toolbar at its top right with a close button and a save button, which writes the image's original
file where the user picks in a save dialog. To save it your own way, handle `ImageSaveRequested`:

```csharp
viewer.ImageSaveRequested += (_, e) =>
{
    SaveWithMyDownloader(e.Uri);
    e.Handled = true;   // the viewer shows no save dialog
};
```

A right click or a long press on a loaded image, zoomed or not, opens a menu of its own in place of the text's: *Copy
image* puts the image on the clipboard, and *Save image…* saves it as the save button does, through
`ImageSaveRequested`. In a browser the menu has no copy item. `CopyImageLabel` and `SaveImageLabel` translate the two
labels.

To hold back images until the user agrees, as a mail client does with images from other sites, set
`ImageRequestFilter`. It is asked on the UI thread for each image source the options allow, and, with the viewer's own
loader, for each redirect target, before anything is requested; an image it refuses shows its alternative text. Set it
before `Markdown`, since an image already requested is not stopped.
`HeldBackImages` lists the sources held back for the current text, and `HeldBackImagesChanged` reports a change in it.
`ReloadHeldBackImages` asks again for those, with the filter as it is then; the images already shown are kept and not
fetched again.

```csharp
var loadAll = false;
viewer.ImageRequestFilter = source => loadAll || source.Host == documentAddress.Host;
viewer.HeldBackImagesChanged += (_, _) => imageBar.IsVisible = viewer.HeldBackImages.Count > 0;

// When the user presses "Load images":
loadAll = true;
viewer.ReloadHeldBackImages();
```

`CodeBlockActions` adds a host's own buttons to code blocks, before the copy button, such as "Insert at cursor" or
"Run". Each receives the block's code and its language. A button shows its label, or with `IconPath` an icon (SVG path
data in a 24 by 24 box) with the label as its tooltip and accessible name. `IsVisible` chooses the blocks that show it;
when its answer depends on something else, such as whether an editor has the focus, call `RefreshCodeBlockActions`
when that changes. The buttons are always shown, as the copy button is, so they work on a touch screen.

```csharp
viewer.CodeBlockActions =
[
    new MarkdownCodeBlockAction("Insert at cursor", block => editor.Replace(editor.SelectionStart, editor.SelectionLength, block.Code))
    {
        IsVisible = block => block.Language == "markdown" && editor.IsKeyboardFocusWithin,
    },
    new MarkdownCodeBlockAction("Save as file", block => SaveAsync(block.Code)) { IconPath = "M5 20h14v-2H5zm7-18-5.5 5.5 1.4 1.4L11 5.8V16h2V5.8l3.1 3.1 1.4-1.4z" },
];
editor.GotFocus += (_, _) => viewer.RefreshCodeBlockActions();
editor.LostFocus += (_, _) => viewer.RefreshCodeBlockActions();
```

Screen readers hear what the Blazor viewer's HTML tells them: headings with their level, links, lists and list items
with the task state, tables, images by their alternative text, and alerts and quotes as groups. Tab moves through the
links and buttons in the order of the text, passing over text without links, and Enter follows a link; following a
link to a footnote or a heading moves the focus there.

## MarkdownReader

A reading area for a viewer: it scrolls the viewer, keeps the text in a centred column (`TextMaxWidth`, 800 by
default), and offers a table of contents. A narrow rail along its edge draws a short line for each heading and marks
the section being read. Pointing at the rail, or clicking it, slides the list of headings out over the text; the pin in
the list keeps it beside the text as a column, the text centring in the room that is left. Picking a heading scrolls
to it.

The viewer is the reader's content and keeps its own properties; the reader scrolls it, so it needs no `ScrollViewer`
around it.

```xml
<md:MarkdownReader OutlinePinned="{Binding OutlinePinned}">
  <md:MarkdownViewer Markdown="{Binding Reply}" ZoomImages="True" />
</md:MarkdownReader>
```

`OutlinePinned` binds both ways, so a host can remember it, and `OutlineSide` moves the rail and the list to the right.
Set `CanPinOutline` to false where there is no room for the column, as on a phone: the pin is not offered and the list
slides out from the rail, while `OutlinePinned` keeps its value for when it is true again.
`TextPadding` is the space around the text, outside `TextMaxWidth`: 20 above, 16 on either side and 24 below by
default.
`OutlineLabel`, `PinOutlineLabel` and `UnpinOutlineLabel` translate the labels. `ScrollViewer` is the scroll viewer the
text scrolls in, for a host that keeps an editor in step with it.

## MarkdownPdf

Writes a Markdown text as a PDF that looks as `MarkdownViewer` shows it, drawn by Skia with text that can be searched
and copied. Call it on the UI thread of a running application with a window or a view: a viewer of its own lays the
text out there, out of sight, in the light theme.

```csharp
await using var file = File.Create(path);
await MarkdownPdf.WriteAsync(markdown, file, new MarkdownPdfOptions
{
    Paper = MarkdownPdfPaper.A4,
    Margin = new Thickness(56.69), // in points: 2 cm
    Author = "Docs team",
    ImageLoader = LoadImageAsync,
});
```

Code blocks and tables wrap to the page's width, the buttons the viewer shows on screen are left out, and a page ends
between lines, table rows and blocks. Web and mail links can be clicked, and links within the text go to the page
their target is on. It waits for every image to load, fail or be held back before it draws. The PDF embeds the glyphs
it uses from the fonts the text is drawn with (`FontFamily`, `CodeFontFamily`, `CjkFontFamily`); no font comes with the
package.

## MarkdownEditor

Edits Markdown as source on AvaloniaEdit, colored the way the viewer reads it, with a toolbar, format commands and list
keys. Put a `MarkdownViewer` beside it for a live preview:

![The editor with its toolbar and line numbers, beside the viewer showing the same text](https://raw.githubusercontent.com/polhem-dev/polhem-markdown/main/docs/images/editor.png)

```xml
<Grid ColumnDefinitions="*,*">
  <md:MarkdownEditor x:Name="Editor" Markdown="{Binding Text}" />
  <md:MarkdownViewer Grid.Column="1" Markdown="{Binding Text}" />
</Grid>
```

The text is in `CodeFontFamily`, monospaced by default. A host that writes prose in a proportional font sets that, keeps
code monospaced with `MonospaceFontFamily` (inline code and fenced blocks), spaces the lines with `LineSpacing` (a multiple
of the font's natural line height), and keeps the text in a centred column of reading width with `TextMaxWidth`, as
`MarkdownReader` does. The line numbers keep a monospaced font of their own (`LineNumbersFontFamily`), so their
digits line up whatever the text's font:

```xml
<md:MarkdownEditor Markdown="{Binding Text}"
                   CodeFontFamily="Inter, PingFang TC" MonospaceFontFamily="Menlo, Consolas, monospace"
                   LineSpacing="1.25" TextMaxWidth="720" />
```

```csharp
Editor.ApplyFormat(MarkdownFormat.Bold);   // toggles bold on the selection, as Ctrl+B or Cmd+B does
Editor.CycleHeading();                     // plain text, then #, ##, ###, then plain text again
Editor.FormatTable();                      // lines up the pipe table the caret is in
```

In a pipe table, Tab and Shift+Tab move to the next and the previous cell and select its text, and Tab in the last cell
adds a row. Each time the table is aligned: the cells are padded so the bars line up, and the delimiter row is drawn
again to the columns' widths with their alignment colons. A wide character, such as a Chinese one, counts as two columns,
so the table lines up in a monospaced font.

`ExpandSelection` grows the selection to the next larger part of the text around it, and `ShrinkSelection` takes it back
the way it came: the word, the sentence (across the paragraph's line breaks), the paragraph with all its lines, each list
item, list, quote, code block (its code, then with its fences), table row or table around it, each section from its
heading, and the whole text. The keys are Shift+Alt+Right and Shift+Alt+Left, or Ctrl+Shift+Cmd+Right and
Ctrl+Shift+Cmd+Left where the command modifier is Cmd, as on macOS; a host's menu calls the methods.

Typing a Markdown marker (`*`, `_`, `` ` ``, `~`, `[` or `(`) over a selection wraps the selection in it instead of
replacing it, and keeps it selected, so `*` twice makes it bold. With nothing selected the character is typed as usual,
and text an input method composes is never taken for a marker.

Pasting an address, such as `https://example.com`, over a selection on one line makes the selection a link to it,
`[selection](https://example.com)`, in one step to undo. Only an address with a scheme the viewer opens by default
(the default `MarkdownOptions.AllowedLinkSchemes`) does; any other text is pasted as usual.

A host that works on part of the text, such as a command that rewrites the selected paragraph, reads and sets the
selection and replaces ranges from code. Each `Replace` is one step to undo, and several ranges replaced together are one
step too, with their offsets in the text as it was before any of them:

```csharp
Editor.SelectionChanged += (_, _) => Status.Text = $"{Editor.SelectionLength} selected";
var paragraph = Editor.SelectedText;

Editor.Select(start, length);                 // selects a range and scrolls it into view
Editor.Replace(start, length, "new text");    // one step to undo
Editor.Replace(
[
    new MarkdownReplacement(0, 5, "Title"),
    new MarkdownReplacement(120, 0, "\n- added item"),
]);                                           // both in one step to undo
```

A host that shows something about parts of the text, such as a change it proposes, marks ranges with a background, an
underline or a strikethrough in a brush of its own, or draws their text in it (`Foreground`, over the syntax colors, for
text such as an assistant's that the user has not changed yet). The marks move with the edits, a mark goes away when all of its text
is deleted, and an owner key clears one host's marks without touching others'. `GetTextBounds` tells where a range or an
offset is in the editor, or `null` while it is out of view, and `ViewChanged` tells when to ask again:

```csharp
var removed = Editor.AddMark(start, length, MarkdownRangeMarkStyle.Strikethrough, Brushes.Red, owner: this);
var added = Editor.AddMark(insertedAt, insertedLength, MarkdownRangeMarkStyle.Background, greenTint, owner: this);

Editor.ViewChanged += (_, _) =>
{
    // Place a popup under the added text, or hide it while that is scrolled out of view.
    if (Editor.GetTextBounds(added.Start, added.Length) is { } bounds)
    {
        Canvas.SetLeft(Popup, bounds.Left);
        Canvas.SetTop(Popup, bounds.Bottom);
    }
};

Editor.ClearMarks(this);    // this host's marks only
```

A host that proposes a change, such as a rewrite from an assistant, shows it before making it with `PreviewReplace`: the
range is struck through and the new text follows it, until the host accepts or rejects the preview. Accepting leaves one
step to undo, which turns the range into the new text, and rejecting leaves none; edits the user makes elsewhere
meanwhile keep their own steps. The user cannot edit the new text while it is shown, and `GetMarkdownWithoutPreview`
gives the text without it, for a host that saves meanwhile:

```csharp
var preview = Editor.PreviewReplace(start, length, rewritten);
preview.PendingChanged += (_, _) => Popup.IsVisible = preview.IsPending;

preview.Accept();    // or preview.Reject()
```

`PreviewRemovedBrush` and `PreviewAddedBrush` set its colours. The gallery in the repository shows a change this way,
with buttons to accept or reject it.

Ctrl+F (⌘F on macOS) in the editor opens the viewer's find bar over the source, with buttons for matching case,
whole words and regular expressions. Every match is highlighted, apart from the host's marks, and the current one is
selected and scrolled into view. Ctrl+H (⌥⌘F on macOS) adds a row to replace the current match, or every match as one
step to undo; with a regular expression, `$1` or `${name}` in the replacement is a group of the match. A host opens the
bar from its own menu, or finds and replaces from code:

```csharp
Editor.OpenReplace();                                            // OpenFind for find only, CloseFind
Editor.Find("colour", MarkdownFindOptions.WholeWord);            // highlights the matches and selects the first
Editor.ReplaceCurrentMatch("color");                             // and selects the next; FindNext, FindPrevious
Editor.ReplaceAllMatches("color");                               // one step to undo
```

When the host's menu or key bindings take these keys, set `HandleFindShortcuts="False"` and call `OpenFind` and
`OpenReplace` from them. `FindMatchBrush`, `FindCurrentMatchBrush` and `FindBarLabels` work as in the viewer.

A host that builds its own Edit menu calls `Undo`, `Redo`, `Cut`, `Copy`, `PasteAsync` and `SelectAll` from it. The editor
redoes on the platform's keys itself (Cmd+Shift+Z on macOS, Ctrl+Y or Ctrl+Shift+Z elsewhere), and a key with Cmd or
Ctrl that nothing takes types nothing.

The toolbar stays on one row: in an editor narrower than its buttons, those that do not fit go into a menu behind a
"More" button at the end of the row (`ToolbarMoreLabel`). The toolbar's labels are English; give your own, or `null` to
keep one. Set `ShowToolbar="False"` to lay out buttons of
your own instead:

```csharp
Editor.ToolbarLabels = item => item switch
{
    MarkdownToolbarItem.Bold => "粗體",
    MarkdownToolbarItem.Italic => "斜體",
    _ => null,
};
```

The editor brings the styles its AvaloniaEdit parts need, so it works under any theme. The gallery in the repository
keeps the editor and the viewer scrolling together.

Each member's XML documentation has the details. The package is at 0.x: a minor version may still change the API. See
the [repository](https://github.com/polhem-dev/polhem-markdown).

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.VisualTree;

namespace Polhem.Markdown.Avalonia.UnitTests.Pdf;

[Collection(HeadlessCollection.Name)]
public class MarkdownPdfTests(HeadlessSession session)
{
    private static readonly string s_paragraphs =
        string.Join("\n\n", Enumerable.Range(0, 80).Select(i => $"Paragraph {i} with some text to fill the page."));

    [Fact(DisplayName = "A short text is one page of A4, and a long one breaks onto more")]
    public Task Pages_FollowTheText() => session.RunAsync(async () =>
    {
        var single = new PdfFile(await PdfHost.WriteAsync("# Title\n\nOne paragraph."));
        var several = new PdfFile(await PdfHost.WriteAsync(s_paragraphs + "\n\n" + s_paragraphs));

        Assert.Single(single.Pages);
        Assert.True(several.Pages.Count >= 3, $"{several.Pages.Count} pages");
        // Skia writes the page size in whole points.
        Assert.All(single.PageSizes.Concat(several.PageSizes), size => Assert.Equal((595.0, 842.0), size));
    });

    [Fact(DisplayName = "The pages are the size of the paper the options name")]
    public Task Pages_Letter() => session.RunAsync(async () =>
    {
        var pdf = new PdfFile(await PdfHost.WriteAsync("Text.", new MarkdownPdfOptions { Paper = MarkdownPdfPaper.Letter, ImageLoader = ViewerHost.NoImages }));

        Assert.Equal((612.0, 792.0), Assert.Single(pdf.PageSizes));
    });

    [Fact(DisplayName = "The title is the first heading's unless the options give one, and the author is the options'")]
    public Task Metadata_TitleAndAuthor() => session.RunAsync(async () =>
    {
        var fromHeading = new PdfFile(await PdfHost.WriteAsync("Intro\n\n# Release notes\n\n## Later"));
        var given = new PdfFile(await PdfHost.WriteAsync(
            "# Heading", new MarkdownPdfOptions { Title = "Given title", Author = "A. Writer", ImageLoader = ViewerHost.NoImages }));

        Assert.Equal("Release notes", fromHeading.Info("Title"));
        Assert.Equal("Given title", given.Info("Title"));
        Assert.Equal("A. Writer", given.Info("Author"));
    });

    [Fact(DisplayName = "A web or mail link opens its address, and a link to a heading goes to the page the heading is on")]
    public Task Links_WebAndInternal() => session.RunAsync(async () =>
    {
        var markdown = "# Top\n\nSee [the site](https://example.com/page), [mail](mailto:a@example.com), [a file](file:///tmp/a.txt) "
            + "and [the end](#the-end).\n\n" + s_paragraphs + "\n\n## The end\n\nLast.";

        var pdf = new PdfFile(await PdfHost.WriteAsync(markdown));

        Assert.Equal(["https://example.com/page", "mailto:a@example.com"], pdf.UriLinks(0));
        Assert.Equal(["pmd-the-end"], pdf.DestinationLinks(0));
        Assert.Equal(pdf.Pages.Count - 1, pdf.Destinations["pmd-the-end"]);
    });

    [Fact(DisplayName = "A link that wraps onto a second line can be clicked on both")]
    public Task Links_Wrapped_OneAreaPerLine() => session.RunAsync(async () =>
    {
        var words = string.Join(' ', Enumerable.Repeat("word", 30));
        var pdf = new PdfFile(await PdfHost.WriteAsync($"Some text and then [{words}](https://example.com/long)."));

        Assert.True(pdf.UriLinks(0).Count >= 2);
        Assert.All(pdf.UriLinks(0), uri => Assert.Equal("https://example.com/long", uri));
    });

    [Fact(DisplayName = "Images are in the PDF, even ones that load after the text is laid out")]
    public Task Images_WaitsForSlowLoads() => session.RunAsync(async () =>
    {
        var png = TestImages.Png(40, 30);
        var options = new MarkdownPdfOptions
        {
            ImageLoader = async (_, cancellationToken) =>
            {
                await Task.Delay(300, cancellationToken);
                return new MemoryStream(png);
            },
        };

        var pdf = new PdfFile(await PdfHost.WriteAsync("![one](https://example.com/1.png)\n\nText ![two](https://example.com/2.png)", options));

        Assert.Equal(2, pdf.ImageCount);
    });

    [Fact(DisplayName = "An image that cannot be loaded leaves its alternative text, and the PDF is still written")]
    public Task Images_Failed_AlternativeText() => session.RunAsync(async () =>
    {
        var options = new MarkdownPdfOptions { ImageLoader = (_, _) => Task.FromException<Stream?>(new HttpRequestException("offline")) };

        var pdf = new PdfFile(await PdfHost.WriteAsync("![a chart](https://example.com/chart.png)", options));

        Assert.Equal(0, pdf.ImageCount);
        Assert.Single(pdf.Pages);
    });

    [Fact(DisplayName = "The images count as settled once each has loaded, failed or been held back")]
    public Task WhenImagesSettled_LoadedFailedAndHeldBack() => session.RunAsync(async () =>
    {
        var png = TestImages.Png(20, 20);
        var viewer = new MarkdownViewer
        {
            IsPrintLayout = true,
            Width = 640,
            ImageRequestFilter = source => !source.AbsolutePath.Contains("held", StringComparison.Ordinal),
            ImageLoader = async (source, cancellationToken) =>
            {
                await Task.Delay(200, cancellationToken);
                return source.AbsolutePath.Contains("bad", StringComparison.Ordinal) ? throw new HttpRequestException("offline") : new MemoryStream(png);
            },
            Markdown = "![ok](https://example.com/ok.png) ![bad](https://example.com/bad.png) ![held](https://example.com/held.png)",
        };
        new Window { Width = 800, Height = 600, Content = viewer }.Show();

        await viewer.WhenImagesSettledAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10));

        var images = viewer.GetVisualDescendants().OfType<global::Polhem.Markdown.Avalonia.Images.ImageView>().ToList();
        Assert.Equal(3, images.Count);
        Assert.All(images, image => Assert.True(image.Shown.IsCompleted));
        Assert.NotNull(images.Single(image => image.AlternativeText == "ok").LoadedImage);
        Assert.Null(images.Single(image => image.AlternativeText == "bad").LoadedImage);
        Assert.Equal([new Uri("https://example.com/held.png")], viewer.HeldBackImages);
    });

    [Fact(DisplayName = "Characters some CJK fonts give as Kangxi radicals are in the text layer as the ideographs")]
    public Task TextLayer_CjkIdeographs() => session.RunAsync(async () =>
    {
        // NOTE: without a CJK font, as on a runner without one, the characters have no glyphs and no text to check.
        if (!FontManager.Current.TryMatchCharacter('人', FontStyle.Normal, FontWeight.Normal, FontStretch.Normal, null, null, out _))
        {
            return;
        }

        var pdf = new PdfFile(await PdfHost.WriteAsync("# 一人心\n\n我們的工作與生活。"));

        var characters = pdf.TextLayerCharacters;
        Assert.All("一人心工生", c => Assert.Contains(c, characters));
        Assert.DoesNotContain(characters, c => c is >= '⺀' and <= '⿟');
    });

    [Fact(DisplayName = "Where a colour emoji font is installed, single emoji and emoji sequences in bold text are drawn")]
    public Task Emoji_BoldText_Drawn() => session.RunAsync(async () =>
    {
        // NOTE: Skia writes each colour emoji glyph as images. A glyph made bold by the drawing has none and is left out
        // of the PDF (polhem-dev/polhem-markdown#184), so bold emoji bring as many images as plain ones.
        if (!HasColourEmojiFont())
        {
            return;
        }

        var plain = new PdfFile(await PdfHost.WriteAsync("😀 and 1️⃣"));
        var bold = new PdfFile(await PdfHost.WriteAsync("**😀 and 1️⃣**"));
        var heading = new PdfFile(await PdfHost.WriteAsync("# 😀 and 1️⃣"));

        Assert.True(plain.ImageCount > 0);
        Assert.Equal(plain.ImageCount, bold.ImageCount);
        Assert.Equal(plain.ImageCount, heading.ImageCount);
    });

    [Fact(DisplayName = "On paper a single emoji in bold text is laid out at normal weight in the emoji font, and on screen it is left to the fallback")]
    public Task Emoji_PrintLayout_SingleEmojiRun() => session.RunAsync(() =>
    {
        var print = ShowPrint("**bold 😀 and 1️⃣**");
        var (_, screen) = ViewerHost.Show("**bold 😀 and 1️⃣**");

        var printRuns = Runs(print).ToList();
        Assert.Contains(printRuns, run => run.Text == "😀" && ReferenceEquals(run.FontFamily, EmojiText.FontFamily) && run.FontWeight == FontWeight.Normal);
        Assert.Contains(printRuns, run => run.Text == "1️⃣" && ReferenceEquals(run.FontFamily, EmojiText.FontFamily));
        Assert.DoesNotContain(Runs(screen), run => run.Text == "😀");
    });

    [Fact(DisplayName = "Where a colour emoji font is installed, a single emoji in bold text on paper is laid out without simulated bold")]
    public Task Emoji_PrintLayout_SingleEmojiNotEmboldened() => session.RunAsync(() =>
    {
        // NOTE: Avalonia 12.2 lays out a single emoji in bold text with simulated bold, which a PDF leaves out; 12.0, which
        // these tests run on, does not. Run against 12.2 without the print layout's split, this test fails.
        if (!HasColourEmojiFont())
        {
            return;
        }
        var viewer = ShowPrint("# 😀 heading\n\n**bold 😀 and 🎉**");

        var emoji = viewer.GetVisualDescendants().OfType<TextBlock>()
            .SelectMany(text => text.TextLayout.TextLines)
            .SelectMany(line => line.TextRuns)
            .OfType<ShapedTextRun>()
            .Where(run => run.Text.ToString().Contains("😀", StringComparison.Ordinal) || run.Text.ToString().Contains("🎉", StringComparison.Ordinal))
            .ToList();

        Assert.NotEmpty(emoji);
        Assert.All(emoji, run => Assert.Equal(FontSimulations.None, run.GlyphRun.GlyphTypeface.FontSimulations));
    });

    [Fact(DisplayName = "On paper a code block has no buttons and wraps, and nothing scrolls")]
    public Task PrintLayout_CodeBlock_WrapsWithoutButtons() => session.RunAsync(() =>
    {
        var line = "var total = " + string.Join(" + ", Enumerable.Range(0, 40).Select(i => "value" + i)) + ";";
        var viewer = ShowPrint($"```csharp\n{line}\n```\n\n$$\n" + string.Join("+", Enumerable.Range(0, 60).Select(i => "x_{" + i + "}")) + "\n$$");

        Assert.DoesNotContain(viewer.GetVisualDescendants().OfType<Button>(), button => button is not ToggleButton);
        Assert.Empty(viewer.GetVisualDescendants().OfType<ScrollViewer>());
        var code = viewer.GetVisualDescendants().OfType<CodeBlockView>().Single();
        Assert.True(code.Bounds.Width <= viewer.Bounds.Width + 0.5);
        Assert.True(viewer.GetVisualDescendants().OfType<MarkdownTextBlock>().Single(text => TextOf(text) == line).TextLayout.TextLines.Count > 1);
    });

    [Fact(DisplayName = "On paper a table wider than the text is narrowed to its width with its cells wrapped, and one that fits keeps its widths")]
    public Task PrintLayout_Table_FitsTheWidth() => session.RunAsync(() =>
    {
        var wide = string.Join(' ', Enumerable.Repeat("long cell text", 20));
        var viewer = ShowPrint($"| A | B |\n|---|---|\n| short | {wide} |\n\n| x | y |\n|---|---|\n| 1 | 2 |");

        var tables = viewer.GetVisualDescendants().OfType<FittedTableView>().ToList();
        Assert.Equal(2, tables.Count);
        Assert.True(tables[0].Bounds.Width <= viewer.Bounds.Width + 0.5);
        var wideCell = viewer.GetVisualDescendants().OfType<MarkdownTextBlock>().Single(text => TextOf(text) == wide);
        Assert.True(wideCell.TextLayout.TextLines.Count > 1);
        Assert.True(tables[1].Bounds.Width < viewer.Bounds.Width / 2);
        Assert.Empty(viewer.GetVisualDescendants().OfType<TableView>());
    });

    [Theory(DisplayName = "A table's columns keep their own widths when they fit, and the narrow ones keep theirs when it does not")]
    [InlineData(new[] { 100.0, 200.0 }, 400, null)]
    [InlineData(new[] { 50.0, 600.0, 400.0 }, 450, new[] { 50.0, 240.0, 160.0 })]
    [InlineData(new[] { 300.0, 300.0 }, 400, new[] { 200.0, 200.0 })]
    public void ColumnWidths_ShareTheRoom(double[] natural, double width, double[]? expected)
    {
        var widths = FittedTableView.ColumnWidths(natural, width);

        if (expected is null)
        {
            Assert.Null(widths);
            return;
        }
        Assert.NotNull(widths);
        Assert.Equal(expected, widths.Select(w => Math.Round(w, 3)));
    }

    [Fact(DisplayName = "A page may end between the lines of a text and between the rows of a table, never inside one")]
    public Task PageBreakSpans_LinesAndRows() => session.RunAsync(() =>
    {
        var viewer = ShowPrint("First line\\\nsecond line\n\n| A | B |\n|---|---|\n| 1 | 2 |\n| 3 | 4 |");

        var spans = viewer.PageBreakSpans();
        var paragraph = viewer.GetVisualDescendants().OfType<MarkdownTextBlock>().First();
        var lines = paragraph.TextLayout.TextLines.Count;
        Assert.True(lines >= 2);
        // The paragraph's lines, then the table's three rows.
        Assert.Equal(lines + 3, spans.Count);
        Assert.All(spans, span => Assert.True(span.Bottom > span.Top));
        var rows = spans.Skip(lines).ToList();
        for (var i = 1; i < rows.Count; i++)
        {
            Assert.True(rows[i].Top >= rows[i - 1].Bottom - 0.5);
        }
    });

    [Fact(DisplayName = "The viewer laid out for the PDF is taken out of the window once the PDF is written")]
    public Task Host_RemovedAfterwards() => session.RunAsync(async () =>
    {
        var window = PdfHost.Show();
        var layer = OverlayLayer.GetOverlayLayer(window)!;
        var before = layer.Children.Count;

        using var output = new MemoryStream();
        await MarkdownPdf.WriteAsync("# Text", output, new MarkdownPdfOptions { ImageLoader = ViewerHost.NoImages });

        Assert.Equal(before, layer.Children.Count);
        Assert.True(output.Length > 0);
        Assert.True(output.CanWrite);
    });

    [Fact(DisplayName = "Margins that leave no room for text are refused")]
    public Task Margins_TooLarge_Throws() => session.RunAsync(async () =>
    {
        PdfHost.Show();
        using var output = new MemoryStream();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            MarkdownPdf.WriteAsync("Text", output, new MarkdownPdfOptions { Margin = new Thickness(400) }));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            MarkdownPdf.WriteAsync("Text", output, new MarkdownPdfOptions { Margin = new Thickness(-1) }));
    });

    [Fact(DisplayName = "Without a window to lay the text out in, writing fails with a reason")]
    public Task NoWindow_Throws() => session.RunAsync(async () =>
    {
        using var output = new MemoryStream();

        await Assert.ThrowsAsync<InvalidOperationException>(() => MarkdownPdf.WriteAsync("Text", output));
    });

    [Fact(DisplayName = "Off the UI thread, writing fails")]
    public Task OffUiThread_Throws() => session.RunAsync(async () =>
    {
        PdfHost.Show();
        using var output = new MemoryStream();

        await Assert.ThrowsAsync<InvalidOperationException>(() => Task.Run(() => MarkdownPdf.WriteAsync("Text", output)));
    });

    [Fact(DisplayName = "A paper size that is not a positive number of points is refused")]
    public void Paper_InvalidSize_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new MarkdownPdfPaper(0, 100));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MarkdownPdfPaper(100, double.NaN));
    }

    /// <summary>A viewer laid out for paper, at the width of A4's text, in a window.</summary>
    private static MarkdownViewer ShowPrint(string markdown)
    {
        var viewer = new MarkdownViewer { IsPrintLayout = true, Width = 640, ImageLoader = ViewerHost.NoImages, Markdown = markdown };
        new Window { Width = 800, Height = 600, Content = new ScrollViewer { Content = viewer } }.Show();
        global::Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        return viewer;
    }

    private static string? TextOf(TextBlock text) => text.Inlines?.Text ?? text.Text;

    private static IEnumerable<global::Avalonia.Controls.Documents.Run> Runs(MarkdownViewer viewer) =>
        viewer.GetVisualDescendants().OfType<TextBlock>().Where(text => text.Inlines is not null)
            .SelectMany(text => Flatten(text.Inlines!));

    private static IEnumerable<global::Avalonia.Controls.Documents.Run> Flatten(IEnumerable<global::Avalonia.Controls.Documents.Inline> inlines)
    {
        foreach (var inline in inlines)
        {
            if (inline is global::Avalonia.Controls.Documents.Run run)
            {
                yield return run;
            }
            else if (inline is global::Avalonia.Controls.Documents.Span span)
            {
                foreach (var inner in Flatten(span.Inlines))
                {
                    yield return inner;
                }
            }
        }
    }

    private static bool HasColourEmojiFont() =>
        FontManager.Current.TryGetGlyphTypeface(new Typeface(EmojiText.FontFamily), out var typeface)
        && EmojiText.FontFamily.FamilyNames.Contains(typeface.FamilyName, StringComparer.OrdinalIgnoreCase);
}

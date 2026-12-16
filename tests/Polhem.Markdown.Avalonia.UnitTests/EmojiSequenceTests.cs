using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AvaloniaEdit.Rendering;
using static Polhem.Markdown.Avalonia.UnitTests.ViewerHost;

namespace Polhem.Markdown.Avalonia.UnitTests;

[Collection(HeadlessCollection.Name)]
public class EmojiSequenceTests(HeadlessSession session)
{
    private const string Keycap1 = "1️⃣";
    private const string KeycapHash = "#️⃣";
    private const string Technologist = "\U0001F468‍\U0001F4BB";
    private const string FlagTaiwan = "\U0001F1F9\U0001F1FC";
    private const string ThumbsUpMediumSkin = "\U0001F44D\U0001F3FD";
    private const string RedHeart = "❤️";
    private const string FlagEngland = "\U0001F3F4\U000E0067\U000E0062\U000E0065\U000E006E\U000E0067\U000E007F";

    public static TheoryData<string> Sequences =>
        [Keycap1, KeycapHash, "*️⃣", "1⃣", Technologist, FlagTaiwan, ThumbsUpMediumSkin, RedHeart, FlagEngland, "©️"];

    [Theory(DisplayName = "A keycap, a character with U+FE0F, a ZWJ sequence, a flag and a skin tone are emoji sequences")]
    [MemberData(nameof(Sequences))]
    public void Find_Sequence_FindsItWhole(string sequence)
    {
        var text = "a " + sequence + " b";

        Assert.Equal([(2, sequence.Length)], EmojiText.Find(text));
    }

    [Theory(DisplayName = "Plain digits, a heart without U+FE0F, a single emoji, CJK text and a ZWJ in Devanagari are not")]
    [InlineData("1 # * 20")]
    [InlineData("❤")]
    [InlineData("\U0001F600")]
    [InlineData("1︎")]
    [InlineData("我踩過的坑")]
    [InlineData("क्‍ष")]
    [InlineData("")]
    public void Find_NotASequence_FindsNothing(string text) => Assert.Empty(EmojiText.Find(text));

    [Fact(DisplayName = "Sequences next to each other are found one by one")]
    public void Find_Adjacent_FindsEach()
    {
        var text = Keycap1 + KeycapHash + Technologist;

        Assert.Equal(
            [(0, Keycap1.Length), (Keycap1.Length, KeycapHash.Length), (Keycap1.Length + KeycapHash.Length, Technologist.Length)],
            EmojiText.Find(text));
    }

    [Fact(DisplayName = "The editor draws each emoji sequence in the emoji font at normal weight, the text around it in its own font")]
    public Task Editor_DrawsSequencesInEmojiFont() => session.RunAsync(() =>
    {
        var line = $"# {Keycap1} 我踩過的坑 {KeycapHash} {Technologist} {FlagTaiwan} {ThumbsUpMediumSkin} {RedHeart}";
        var editor = ShowEditor(line + "\nplain 1 and # text");

        foreach (var sequence in new[] { Keycap1, KeycapHash, Technologist, FlagTaiwan, ThumbsUpMediumSkin, RedHeart })
        {
            var element = ElementAt(editor, line.IndexOf(sequence, StringComparison.Ordinal));
            Assert.Equal(sequence.Length, element.DocumentLength);
            Assert.Same(EmojiText.FontFamily, element.TextRunProperties.Typeface.FontFamily);
            Assert.Equal(FontWeight.Normal, element.TextRunProperties.Typeface.Weight);
        }

        Assert.Same(editor.CodeFontFamily, ElementAt(editor, line.IndexOf('我', StringComparison.Ordinal)).TextRunProperties.Typeface.FontFamily);
        var plain = line.Length + 1;
        Assert.Same(editor.CodeFontFamily, ElementAt(editor, plain + "plain ".Length).TextRunProperties.Typeface.FontFamily);
    });

    [Fact(DisplayName = "The editor keeps the text, and a caret position before and after each emoji sequence at its offset")]
    public Task Editor_KeepsTextAndCaretPositions() => session.RunAsync(() =>
    {
        var text = $"# {Keycap1} x {KeycapHash} y {Technologist} z";
        var editor = ShowEditor(text);
        var textView = editor.TextEditor.TextArea.TextView;
        var visualLine = textView.GetOrConstructVisualLine(editor.TextEditor.Document.GetLineByNumber(1));

        Assert.Equal(text, editor.TextEditor.Document.Text);
        Assert.Equal(text, editor.Markdown);
        for (var offset = 0; offset <= text.Length; offset++)
        {
            Assert.Equal(offset, visualLine.GetVisualColumn(offset));
        }

        var afterTechnologist = text.IndexOf(Technologist, StringComparison.Ordinal) + Technologist.Length;
        editor.TextEditor.TextArea.Caret.Offset = afterTechnologist;
        Assert.Equal(afterTechnologist, editor.TextEditor.CaretOffset);
    });

    [Fact(DisplayName = "The viewer draws each emoji sequence in a run of its own in the emoji font, keeping the text")]
    public Task Viewer_DrawsSequencesInEmojiFont() => session.RunAsync(() =>
    {
        var (_, viewer) = Show($"{Keycap1} x **{KeycapHash}** {Technologist}");

        var text = Assert.IsType<TextBlock>(Assert.Single(Blocks(viewer)), exactMatch: false);
        Assert.Equal($"{Keycap1} x {KeycapHash} {Technologist}", text.Inlines!.Text);
        var runs = Runs(text.Inlines).ToList();
        Assert.Equal([Keycap1, " x ", KeycapHash, " ", Technologist], runs.Select(run => run.Text));
        Assert.All(runs, run => Assert.Equal(
            EmojiText.Find(run.Text!).Count == 1, ReferenceEquals(EmojiText.FontFamily, run.FontFamily)));
        Assert.Equal(FontWeight.Normal, runs.Single(run => run.Text == KeycapHash).FontWeight);
    });

    [Fact(DisplayName = "In a heading and in bold text, the viewer draws each emoji sequence at normal weight")]
    public Task Viewer_BoldText_SequencesAtNormalWeight() => session.RunAsync(() =>
    {
        var (_, viewer) = Show($"# {Keycap1} heading {FlagTaiwan}\n\n**bold {RedHeart} {Technologist}** and {ThumbsUpMediumSkin}");

        var blocks = Blocks(viewer).Cast<TextBlock>().ToList();
        var heading = Runs(blocks[0].Inlines!).ToList();
        var paragraph = Runs(blocks[1].Inlines!).ToList();
        Assert.All(
            heading.Concat(paragraph).Where(run => EmojiText.Find(run.Text!).Count == 1),
            run => Assert.Equal(FontWeight.Normal, run.FontWeight));
        Assert.True(blocks[0].FontWeight > FontWeight.Normal);
        Assert.Equal(FontWeight.Bold, paragraph.Single(run => run.Text == "bold ").FontWeight);
    });

    [Fact(DisplayName = "Where a colour emoji font is installed, an emoji sequence in bold text is laid out without simulated bold")]
    public Task Viewer_BoldText_SequencesNotEmboldened() => session.RunAsync(() =>
    {
        var (_, viewer) = Show($"# {Keycap1} heading\n\n**bold {KeycapHash} {Technologist} {FlagTaiwan} {ThumbsUpMediumSkin} {RedHeart}**");

        var emojiFamilies = EmojiText.FontFamily.FamilyNames.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var sequences = Blocks(viewer).Cast<TextBlock>()
            .SelectMany(block => block.TextLayout.TextLines)
            .SelectMany(line => line.TextRuns)
            .OfType<ShapedTextRun>()
            .Where(run => EmojiText.Find(run.Text.ToString()).Count == 1)
            .ToList();
        Assert.Equal(6, sequences.Count);

        // NOTE: without a colour emoji font, as on the Linux CI runners, the sequence is laid out in whatever font has
        // its characters, so there is nothing to check here. The test above covers the weight the runs ask for.
        foreach (var run in sequences.Where(run => emojiFamilies.Contains(run.GlyphRun.GlyphTypeface.FamilyName)))
        {
            Assert.Equal(FontSimulations.None, run.GlyphRun.GlyphTypeface.FontSimulations);
        }
    });

    [Fact(DisplayName = "With a CJK font family, the viewer splits out emoji sequences and CJK text alike")]
    public Task Viewer_CjkFontFamily_SplitsBoth() => session.RunAsync(() =>
    {
        var cjk = new FontFamily("PingFang TC, Noto Sans CJK TC");
        var viewer = new MarkdownViewer { ImageLoader = NoImages, CjkFontFamily = cjk, Markdown = $"{Keycap1} 我踩過的坑 ok" };
        new Window { Content = viewer }.Show();
        Dispatcher.UIThread.RunJobs();

        var runs = Runs(Assert.IsType<TextBlock>(Assert.Single(Blocks(viewer)), exactMatch: false).Inlines!).ToList();
        Assert.Equal([Keycap1, " ", "我踩過的坑", " ok"], runs.Select(run => run.Text));
        Assert.Same(EmojiText.FontFamily, runs[0].FontFamily);
        Assert.Same(cjk, runs[2].FontFamily);
        Assert.False(runs[3].IsSet(TextElement.FontFamilyProperty));
    });

    [Fact(DisplayName = "The table of contents draws each emoji sequence of a heading in the emoji font at normal weight, keeping the text")]
    public Task Outline_DrawsSequencesInEmojiFont() => session.RunAsync(() =>
    {
        var viewer = new MarkdownViewer { ImageLoader = NoImages, Markdown = $"# {Keycap1} 軟體框架\n\n## Team {Technologist}\n\n## Plain" };
        var reader = new MarkdownReader { Viewer = viewer, OutlinePinned = true };
        new Window { Width = 1200, Height = 600, Content = reader }.Show();
        Dispatcher.UIThread.RunJobs();

        var entries = reader.Outline.Entries.ToList();
        entries[0].IsCurrent = true;
        var first = Runs(EntryText(entries[0]).Inlines!).ToList();
        Assert.Equal([Keycap1, " 軟體框架"], first.Select(run => run.Text));
        Assert.Same(EmojiText.FontFamily, first[0].FontFamily);
        Assert.Equal(FontWeight.Normal, first[0].FontWeight);
        Assert.False(first[1].IsSet(TextElement.FontFamilyProperty));
        var second = Runs(EntryText(entries[1]).Inlines!).ToList();
        Assert.Equal(["Team ", Technologist], second.Select(run => run.Text));
        Assert.Same(EmojiText.FontFamily, second[1].FontFamily);
        Assert.Equal("Plain", EntryText(entries[2]).Inlines!.Text);
    });

    private static TextBlock EntryText(OutlineEntry entry) => entry.GetVisualDescendants().OfType<TextBlock>().Single();

    private static MarkdownEditor ShowEditor(string markdown)
    {
        var editor = new MarkdownEditor { Markdown = markdown, CodeFontFamily = new FontFamily("Helvetica, Arial, DejaVu Sans") };
        new Window { Width = 1200, Height = 400, Content = editor }.Show();
        Dispatcher.UIThread.RunJobs();
        editor.TextEditor.TextArea.TextView.EnsureVisualLines();
        return editor;
    }

    private static VisualLineElement ElementAt(MarkdownEditor editor, int offset)
    {
        var textView = editor.TextEditor.TextArea.TextView;
        var line = editor.TextEditor.Document.GetLineByOffset(offset);
        var column = offset - line.Offset;
        return textView.GetOrConstructVisualLine(line).Elements.First(element =>
            column >= element.RelativeTextOffset && column < element.RelativeTextOffset + element.DocumentLength);
    }

    private static IEnumerable<Run> Runs(InlineCollection inlines)
    {
        foreach (var inline in inlines)
        {
            if (inline is Run run)
            {
                yield return run;
            }
            else if (inline is Span span)
            {
                foreach (var inner in Runs(span.Inlines))
                {
                    yield return inner;
                }
            }
        }
    }
}

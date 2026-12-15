using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Avalonia.Threading;
using static Polhem.Markdown.Avalonia.UnitTests.ViewerHost;

namespace Polhem.Markdown.Avalonia.UnitTests;

/// <summary>The viewer's block spacing, heading scale and heading rule (polhem-dev/polhem-markdown#223).</summary>
[Collection(HeadlessCollection.Name)]
public class LayoutPropertyTests(HeadlessSession session)
{
    private const string Text = """
        # One

        ## Two

        ### Three

        #### Four

        ##### Five

        ###### Six

        A paragraph.
        """;

    private static StackPanel Panel(MarkdownViewer viewer) => (StackPanel)Blocks(viewer).First().Parent!;

    private static double FontSize(MarkdownViewer viewer) => viewer.GetValue(TextElement.FontSizeProperty);

    private static List<MarkdownTextBlock> Headings(MarkdownViewer viewer) =>
        [.. Blocks(viewer).Take(6).Select(block => block as MarkdownTextBlock ?? (MarkdownTextBlock)((Border)block).Child!)];

    private static void Run() => Dispatcher.UIThread.RunJobs();

    [Fact(DisplayName = "By default blocks are 8 pixels apart at any font size")]
    public Task BlockSpacing_DefaultsToEightPixels() => session.RunAsync(() =>
    {
        var (_, viewer) = Show(Text);
        Assert.Null(viewer.BlockSpacing);
        Assert.Equal(8, Panel(viewer).Spacing);

        TextElement.SetFontSize(viewer, 24);
        Run();
        Assert.Equal(8, Panel(viewer).Spacing);
    });

    [Fact(DisplayName = "A block spacing is a multiple of the font size, follows it, and applies to an open text at once")]
    public Task BlockSpacing_ScalesWithTheFontSize() => session.RunAsync(() =>
    {
        var (_, viewer) = Show(Text);
        var first = Blocks(viewer).First();

        viewer.BlockSpacing = 1;
        Run();
        Assert.Equal(FontSize(viewer), Panel(viewer).Spacing);
        Assert.Same(first, Blocks(viewer).First());

        TextElement.SetFontSize(viewer, 20);
        Run();
        Assert.Equal(20, Panel(viewer).Spacing);

        viewer.BlockSpacing = 0.5;
        Run();
        Assert.Equal(10, Panel(viewer).Spacing);
        var blocks = Blocks(viewer).ToList();
        Assert.Equal(blocks[0].Bounds.Bottom + 10, blocks[1].Bounds.Top, 1);

        viewer.BlockSpacing = null;
        Run();
        Assert.Equal(8, Panel(viewer).Spacing);

        Assert.Throws<ArgumentException>(() => viewer.BlockSpacing = -1);
        Assert.Throws<ArgumentException>(() => viewer.BlockSpacing = double.NaN);
    });

    [Fact(DisplayName = "By default headings are 1.5, 1.3, 1.15, 1, 1 and 1 times the font size")]
    public Task HeadingScale_DefaultsToTodaysSizes() => session.RunAsync(() =>
    {
        var (_, viewer) = Show(Text);
        Assert.Equal([1.5, 1.3, 1.15, 1.0, 1.0, 1.0], viewer.HeadingScale);

        var size = FontSize(viewer);
        Assert.Equal([size * 1.5, size * 1.3, size * 1.15, size, size, size], Headings(viewer).Select(heading => heading.FontSize));
    });

    [Fact(DisplayName = "A heading scale sizes each level and an open text's front matter title, and needs six positive values")]
    public Task HeadingScale_ResizesAnOpenText() => session.RunAsync(() =>
    {
        var (_, viewer) = Show("---\ntitle: Front\n---\n\n" + Text, new MarkdownOptions { ShowFrontMatter = true });
        var size = FontSize(viewer);

        viewer.HeadingScale = [2.0, 1.5, 1.25, 1.0, 0.875, 0.85];
        Run();
        var headings = Blocks(viewer).Skip(1).Take(6).Cast<MarkdownTextBlock>().Select(heading => heading.FontSize);
        Assert.Equal([size * 2.0, size * 1.5, size * 1.25, size, size * 0.875, size * 0.85], headings);
        var title = Descendants<MarkdownTextBlock>((Control)Blocks(viewer).First()).First();
        Assert.Equal(size * 2.0, title.FontSize);

        Assert.Throws<ArgumentException>(() => viewer.HeadingScale = [2.0, 1.5]);
        Assert.Throws<ArgumentException>(() => viewer.HeadingScale = [2.0, 1.5, 1.25, 1.0, 0.875, 0]);
    });

    [Fact(DisplayName = "By default no heading draws a rule")]
    public Task HeadingRules_AreOffByDefault() => session.RunAsync(() =>
    {
        var (_, viewer) = Show(Text);
        Assert.False(viewer.ShowHeadingRules);
        Assert.All(Blocks(viewer).Take(6), block => Assert.IsType<MarkdownTextBlock>(block));
    });

    [Fact(DisplayName = "With heading rules on, an open text draws a rule in the rule brush below level 1 and 2 headings only")]
    public Task HeadingRules_DrawBelowTheFirstTwoLevels() => session.RunAsync(() =>
    {
        var (_, viewer) = Show(Text);
        viewer.ShowHeadingRules = true;
        Run();

        var blocks = Blocks(viewer).ToList();
        foreach (var ruled in blocks.Take(2).Cast<Border>())
        {
            Assert.Equal(1, ruled.BorderThickness.Bottom);
            Assert.Same(viewer.RuleBrush, ruled.BorderBrush);
            var text = Assert.IsType<MarkdownTextBlock>(ruled.Child);
            Assert.Equal(text.FontSize * 0.3, ruled.Padding.Bottom, 3);
        }
        Assert.All(blocks.Skip(2).Take(4), block => Assert.IsType<MarkdownTextBlock>(block));

        var brush = new SolidColorBrush(Colors.Red);
        viewer.RuleBrush = brush;
        Run();
        Assert.Same(brush, ((Border)Blocks(viewer).First()).BorderBrush);

        Assert.True(viewer.ScrollToHeading("one"));

        viewer.ShowHeadingRules = false;
        Run();
        Assert.All(Blocks(viewer).Take(6), block => Assert.IsType<MarkdownTextBlock>(block));
    });
}

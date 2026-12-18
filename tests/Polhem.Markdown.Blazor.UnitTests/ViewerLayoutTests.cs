using Bunit;

namespace Polhem.Markdown.Blazor.UnitTests;

// The rule under headings (polhem-dev/polhem-markdown#239). The space between blocks and the heading sizes are CSS
// variables in polhem-markdown.css, which the browser applies; the gallery shows them.
public class ViewerLayoutTests : BunitContext
{
    private const string Text = "# Title\n\nText.\n\n## Part\n\nMore.";

    private IRenderedComponent<MarkdownViewer> Show(bool rules, string? extraClass = null) =>
        Render<MarkdownViewer>(parameters => parameters
            .Add(viewer => viewer.Markdown, Text)
            .Add(viewer => viewer.ShowHeadingRules, rules)
            .Add(viewer => viewer.Class, extraClass));

    [Fact(DisplayName = "Headings draw no rule by default")]
    public void Default_NoRules()
    {
        var viewer = Show(rules: false);

        Assert.Equal("pmd", viewer.Find("div.pmd").ClassName);
    }

    [Theory(DisplayName = "ShowHeadingRules marks the viewer's element, beside the host's own classes")]
    [InlineData(null, "pmd pmd-heading-rules")]
    [InlineData("  ", "pmd pmd-heading-rules")]
    [InlineData("wide", "pmd pmd-heading-rules wide")]
    public void ShowHeadingRules_MarksViewer(string? extraClass, string expected)
    {
        var viewer = Show(rules: true, extraClass);

        Assert.Equal(expected, viewer.Find("div.pmd").ClassName);
    }

    [Fact(DisplayName = "Turning the rules off and on changes the viewer's element and keeps its blocks")]
    public void ShowHeadingRules_Toggles()
    {
        var viewer = Show(rules: true);
        var blocks = viewer.FindComponents<MarkdownBlock>().Select(block => block.RenderCount).ToList();

        viewer.Render(parameters => parameters.Add(viewer => viewer.ShowHeadingRules, false));
        Assert.Equal("pmd", viewer.Find("div.pmd").ClassName);

        viewer.Render(parameters => parameters.Add(viewer => viewer.ShowHeadingRules, true));
        Assert.Equal("pmd pmd-heading-rules", viewer.Find("div.pmd").ClassName);
        Assert.Equal(blocks, viewer.FindComponents<MarkdownBlock>().Select(block => block.RenderCount));
    }
}

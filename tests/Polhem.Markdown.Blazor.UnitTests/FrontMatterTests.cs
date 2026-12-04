using Bunit;

namespace Polhem.Markdown.Blazor.UnitTests;

/// <summary>Front matter shown at the top of the text (polhem-dev/polhem-markdown#195).</summary>
public class FrontMatterTests : BunitContext
{
    private const string Post = "---\ntitle: An <order>\ndate: 2024-05-01\nauthor: Jane\ntags: [a, b]\nhome: https://example.com/\nmap:\n  k: v\n---\n# The order";

    public FrontMatterTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    private IRenderedComponent<MarkdownViewer> Show(string markdown, bool show = true, string? label = null) =>
        Render<MarkdownViewer>(parameters =>
        {
            parameters.Add(viewer => viewer.Markdown, markdown).Add(viewer => viewer.Options, new MarkdownOptions { ShowFrontMatter = show });
            if (label is not null)
            {
                parameters.Add(viewer => viewer.FrontMatterMoreLabel, label);
            }
        });

    [Fact(DisplayName = "Front matter renders as MarkdownHtml writes it, with the other fields behind a closed toggle")]
    public void Render_Shown()
    {
        var html = MarkdownHtml.ToFragment(Post, new MarkdownOptions { ShowFrontMatter = true });
        var fields = html[html.IndexOf("<dl", StringComparison.Ordinal)..(html.IndexOf("</dl>", StringComparison.Ordinal) + 5)];

        var viewer = Show(Post);

        var block = viewer.Find(".pmd-front-matter");
        Assert.Equal("group", block.GetAttribute("role"));
        Assert.Equal("An <order>", block.QuerySelector(".pmd-front-matter-title")!.TextContent);
        Assert.Equal(["2024-05-01 · Jane", "a", "b"], block.QuerySelectorAll(".pmd-front-matter-byline > span").Select(span => span.TextContent));
        var more = block.QuerySelector("details.pmd-front-matter-more")!;
        Assert.False(more.HasAttribute("open"));
        Assert.Equal("More", more.QuerySelector("summary")!.TextContent);
        more.QuerySelector("dl")!.MarkupMatches(fields);
    }

    [Fact(DisplayName = "The label of More is a parameter")]
    public void More_Label()
    {
        Assert.Equal("更多", Show(Post, label: "更多").Find(".pmd-front-matter-more > summary").TextContent);
    }

    [Fact(DisplayName = "The title is not a heading of the text")]
    public void Title_NotAHeading()
    {
        var viewer = Show(Post);

        Assert.Equal(["The order"], viewer.Instance.Headings.Select(heading => heading.Text));
        Assert.Single(viewer.FindAll("h1"));
    }

    [Fact(DisplayName = "With the option off nothing of the front matter renders, YAML or TOML")]
    public void Render_Hidden()
    {
        Show(Post, show: false).MarkupMatches("<div class=\"pmd\"><h1 tabindex=\"-1\">The order</h1></div>");
        Show("+++\ntitle = 'x'\n+++\nText.", show: false).MarkupMatches("<div class=\"pmd\"><p>Text.</p></div>");
    }
}

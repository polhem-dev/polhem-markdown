using Bunit;

namespace Polhem.Markdown.Blazor.UnitTests;

// Images a host holds back until the user agrees (polhem-dev/polhem-markdown#170).
public class HeldBackImageTests : BunitContext
{
    private const string Text = "![local](https://docs.example/a.png)\n\n![tracker](https://ads.example/b.png)\n\nText.";

    private bool _allowAll;
    private readonly List<Uri> _asked = [];
    private readonly List<IReadOnlyList<Uri>> _reports = [];

    private bool Filter(Uri source)
    {
        _asked.Add(source);
        return _allowAll || source.Host == "docs.example";
    }

    private IRenderedComponent<MarkdownViewer> Show(string markdown) =>
        Render<MarkdownViewer>(parameters => parameters
            .Add(viewer => viewer.Markdown, markdown)
            .Add(viewer => viewer.ImageRequestFilter, Filter)
            .Add(viewer => viewer.OnHeldBackImagesChanged, sources => _reports.Add(sources)));

    [Fact(DisplayName = "An image the filter refuses is its alternative text, with nothing that would request it, and is listed")]
    public void Refused_IsTextAndListed()
    {
        var viewer = Show(Text);

        var image = Assert.Single(viewer.FindAll("img"));
        Assert.Equal("https://docs.example/a.png", image.GetAttribute("src"));
        Assert.Equal("tracker", viewer.FindAll("p")[1].TextContent);
        Assert.DoesNotContain("ads.example", viewer.Markup, StringComparison.Ordinal);
        Assert.Equal([new Uri("https://ads.example/b.png")], viewer.Instance.HeldBackImages);
        Assert.Equal([new Uri("https://ads.example/b.png")], Assert.Single(_reports));
    }

    [Fact(DisplayName = "Each source is asked about once while it is shown, and an edit elsewhere asks nothing again")]
    public void Filter_AskedOncePerSource()
    {
        var viewer = Show(Text);
        viewer.Render(parameters => parameters.Add(component => component.Markdown, Text + " More."));

        Assert.Equal(2, _asked.Count);
        Assert.Single(_reports);
    }

    [Fact(DisplayName = "Loading again asks the filter as it is now, and renders only the blocks of the images held back")]
    public async Task Reload_RendersHeldBackBlocks()
    {
        var viewer = Show(Text);
        var before = viewer.Instance.BlockRenderCount;

        _allowAll = true;
        await viewer.InvokeAsync(() => viewer.Instance.ReloadHeldBackImagesAsync());

        Assert.Equal(2, viewer.FindAll("img").Count);
        Assert.Equal(1, viewer.Instance.BlockRenderCount - before);
        Assert.Empty(viewer.Instance.HeldBackImages);
        Assert.Empty(_reports[^1]);
        Assert.Equal(3, _asked.Count);
    }

    [Fact(DisplayName = "An image with a theme source the filter refuses is held back whole")]
    public void ThemeSource_HoldsBackWholeImage()
    {
        var viewer = Show("<picture><source media=\"(prefers-color-scheme: dark)\" srcset=\"https://ads.example/dark.png\">"
            + "<img alt=\"logo\" src=\"https://docs.example/light.png\"></picture>");

        Assert.Empty(viewer.FindAll("img"));
        Assert.Empty(viewer.FindAll("source"));
        Assert.Equal([new Uri("https://ads.example/dark.png")], viewer.Instance.HeldBackImages);
    }

    [Fact(DisplayName = "An image held back that leaves the text leaves the list")]
    public void RemovedImage_LeavesList()
    {
        var viewer = Show(Text);

        viewer.Render(parameters => parameters.Add(component => component.Markdown, "Text."));

        Assert.Empty(viewer.Instance.HeldBackImages);
        Assert.Equal(2, _reports.Count);
    }

    [Fact(DisplayName = "Without a filter every image the options allow is shown, and none is listed")]
    public void NoFilter_ShowsAll()
    {
        var viewer = Render<MarkdownViewer>(parameters => parameters.Add(component => component.Markdown, Text));

        Assert.Equal(2, viewer.FindAll("img").Count);
        Assert.Empty(viewer.Instance.HeldBackImages);
    }
}

using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Polhem.Markdown.Blazor.UnitTests;

// The viewer's side of copying and the Edit commands. The text a selection copies as is built in the page, and tested in
// tests/js/viewer-copy.test.mjs.
public class ViewerCopyTests : BunitContext
{
    private const string ModulePath = "./_content/Polhem.Markdown.Blazor/polhem-markdown.js";

    private readonly BunitJSModuleInterop _module;

    public ViewerCopyTests()
    {
        _module = JSInterop.SetupModule(ModulePath);
        _module.Mode = JSRuntimeMode.Loose;
        SetRendererInfo(new RendererInfo("Server", isInteractive: true));
    }

    private IRenderedComponent<MarkdownViewer> Show(string markdown) =>
        Render<MarkdownViewer>(parameters => parameters.Add(viewer => viewer.Markdown, markdown));

    [Fact(DisplayName = "The first press in the viewer has the page take its copies, once, and a viewer never pressed loads nothing")]
    public async Task FirstPress_WatchesCopies()
    {
        var viewer = Show("Some *text*.");
        Assert.Empty(_module.Invocations["watchCopy"]);

        await viewer.Find("div.pmd").PointerDownAsync(new());

        Assert.Single(_module.Invocations["watchCopy"]);
        Assert.True(viewer.Instance.CopyWatched);

        // Once the page takes the copies, the viewer listens for no more presses.
        Assert.Throws<MissingEventHandlerException>(() => viewer.Find("div.pmd").PointerDown());
    }

    [Fact(DisplayName = "Select all, copy and the selected text ask the page")]
    public async Task EditCommands_AskPage()
    {
        _module.Setup<bool>("copy", _ => true).SetResult(true);
        _module.Setup<string>("selectedText", _ => true).SetResult("Some text.");
        var viewer = Show("Some *text*.");

        await viewer.InvokeAsync(() => viewer.Instance.SelectAllAsync());
        Assert.True(await viewer.InvokeAsync(() => viewer.Instance.CopyAsync()));
        Assert.Equal("Some text.", await viewer.InvokeAsync(() => viewer.Instance.GetSelectedTextAsync()));
        Assert.Single(_module.Invocations["selectAll"]);
    }

    [Fact(DisplayName = "Rendered statically, the commands do nothing and the selected text is empty")]
    public async Task Static_DoesNothing()
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));
        var viewer = Show("Some text.");

        Assert.False(await viewer.InvokeAsync(() => viewer.Instance.CopyAsync()));
        Assert.Equal("", await viewer.InvokeAsync(() => viewer.Instance.GetSelectedTextAsync()));
        Assert.Empty(_module.Invocations["copy"]);
    }

    [Fact(DisplayName = "A call the page fails is taken as nothing done: no copy, no text, and the copies not taken")]
    public async Task PageFailure_TakenAsNothing()
    {
        _module.Setup<bool>("copy", _ => true).SetException(new JSException("The viewer left the page."));
        _module.Setup<string>("selectedText", _ => true).SetException(new JSException("The viewer left the page."));
        _module.SetupVoid("selectAll", _ => true).SetException(new JSException("The viewer left the page."));
        _module.SetupVoid("watchCopy", _ => true).SetException(new JSException("The viewer left the page."));
        var viewer = Show("Some text.");

        Assert.False(await viewer.InvokeAsync(() => viewer.Instance.CopyAsync()));
        Assert.Equal("", await viewer.InvokeAsync(() => viewer.Instance.GetSelectedTextAsync()));
        await viewer.InvokeAsync(() => viewer.Instance.SelectAllAsync());
        await viewer.Find("div.pmd").PointerDownAsync(new());
        Assert.False(viewer.Instance.CopyWatched);
    }

    [Fact(DisplayName = "A call that times out or loses the circuit is taken as nothing done too")]
    public async Task TimeoutAndDisconnect_TakenAsNothing()
    {
        _module.Setup<bool>("copy", _ => true).SetException(new TaskCanceledException());
        _module.Setup<string>("selectedText", _ => true).SetException(new JSDisconnectedException("The circuit is gone."));
        var viewer = Show("Some text.");

        Assert.False(await viewer.InvokeAsync(() => viewer.Instance.CopyAsync()));
        Assert.Equal("", await viewer.InvokeAsync(() => viewer.Instance.GetSelectedTextAsync()));
    }
}

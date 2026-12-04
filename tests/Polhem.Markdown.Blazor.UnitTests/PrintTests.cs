using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Polhem.Markdown.Blazor.UnitTests;

// Printing the viewer (polhem-dev/polhem-markdown#189). Marking the page for the print is tested in
// tests/js/print.test.mjs; what the print looks like is up to the browser and checked by hand.
public class PrintTests : BunitContext
{
    private const string ModulePath = "./_content/Polhem.Markdown.Blazor/polhem-markdown.js";

    private readonly BunitJSModuleInterop _module;

    public PrintTests()
    {
        _module = JSInterop.SetupModule(ModulePath);
        _module.Mode = JSRuntimeMode.Loose;
        SetRendererInfo(new RendererInfo("Server", isInteractive: true));
    }

    private IRenderedComponent<MarkdownViewer> Show(string markdown) =>
        Render<MarkdownViewer>(parameters => parameters.Add(viewer => viewer.Markdown, markdown));

    [Fact(DisplayName = "Printing asks the page to print the viewer's own element")]
    public async Task Print_AsksPageWithRoot()
    {
        var viewer = Show("# Title\n\nSome text.");

        Assert.True(await viewer.InvokeAsync(() => viewer.Instance.PrintAsync()));

        var call = Assert.Single(_module.Invocations["print"]);
        var root = Assert.IsType<ElementReference>(Assert.Single(call.Arguments));
        Assert.Equal(viewer.Find("div.pmd").GetAttribute("blazor:elementReference"), root.Id);
    }

    [Fact(DisplayName = "Rendered statically, printing does nothing")]
    public async Task Static_DoesNothing()
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));
        var viewer = Show("Some text.");

        Assert.False(await viewer.InvokeAsync(() => viewer.Instance.PrintAsync()));
        Assert.Empty(_module.Invocations["print"]);
    }

    [Fact(DisplayName = "A print the page fails, times out or loses the circuit over is taken as not asked for")]
    public async Task PageFailure_TakenAsNotAsked()
    {
        var viewer = Show("Some text.");

        _module.SetupVoid("print", _ => true).SetException(new JSException("The viewer left the page."));
        Assert.False(await viewer.InvokeAsync(() => viewer.Instance.PrintAsync()));

        _module.SetupVoid("print", _ => true).SetException(new TaskCanceledException());
        Assert.False(await viewer.InvokeAsync(() => viewer.Instance.PrintAsync()));

        _module.SetupVoid("print", _ => true).SetException(new JSDisconnectedException("The circuit is gone."));
        Assert.False(await viewer.InvokeAsync(() => viewer.Instance.PrintAsync()));
    }

    [Fact(DisplayName = "The stylesheet's print rules leave out the buttons, wrap code and tables, and print the viewer alone when marked")]
    public void StyleSheet_HasPrintRules()
    {
        var css = ViewerCss();
        var start = css.IndexOf("@media print {", StringComparison.Ordinal);
        Assert.True(start >= 0);
        var print = css[start..];

        foreach (var rule in new[]
        {
            ".pmd .pmd-copy,", ".pmd .pmd-code-action,", ".pmd .pmd-table-expand {\n    display: none !important;",
            ".pmd .pmd-code pre code {\n    white-space: pre-wrap;", ".pmd :where(th, td) {\n    white-space: normal;",
            ".pmd :where(.pmd-code, .pmd-diagram, .pmd-math, tr, img) {\n    break-inside: avoid;",
            "html[data-pmd-printing] body :not([data-pmd-print-path], [data-pmd-print-root], [data-pmd-print-root] *) {",
        })
        {
            Assert.Contains(rule, print, StringComparison.Ordinal);
        }
    }

    // The core package embeds the Blazor viewer's stylesheet for its HTML, so the test reads that copy of the file.
    private static string ViewerCss()
    {
        using var stream = typeof(MarkdownHtml).Assembly.GetManifestResourceStream("Polhem.Markdown.Output.polhem-markdown.css")!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().ReplaceLineEndings("\n");
    }
}

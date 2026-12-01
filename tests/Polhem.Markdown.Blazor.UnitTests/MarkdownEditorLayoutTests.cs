using Bunit;
using Microsoft.AspNetCore.Components;

namespace Polhem.Markdown.Blazor.UnitTests;

// The layout a host sets for prose: line spacing, a text column and the space after the line numbers.
public class MarkdownEditorLayoutTests : BunitContext
{
    private const string ModulePath = "./_content/Polhem.Markdown.Blazor/polhem-markdown-editor.js";

    private readonly BunitJSModuleInterop _module;

    public MarkdownEditorLayoutTests()
    {
        _module = JSInterop.SetupModule(ModulePath);
        _module.Mode = JSRuntimeMode.Loose;
        SetRendererInfo(new RendererInfo("Server", isInteractive: true));
    }

    private IRenderedComponent<MarkdownEditor> Edit(Action<ComponentParameterCollectionBuilder<MarkdownEditor>>? parameters = null) =>
        Render<MarkdownEditor>(builder =>
        {
            builder.Add(editor => editor.Markdown, "text");
            parameters?.Invoke(builder);
        });

    [Fact(DisplayName = "By default the text's area sets no variables, so the stylesheet's and the host's apply")]
    public void Defaults_SetNothing()
    {
        var editor = Edit();

        Assert.False(editor.Find(".pmd-editor-body").HasAttribute("style"));
        Assert.Equal(0.0, Assert.IsType<object[]>(Assert.Single(_module.Invocations["init"]).Arguments[6])[1]);
    }

    [Fact(DisplayName = "A text width and the space after the line numbers become CSS variables of the text's area")]
    public void TextWidthAndGap_SetVariables()
    {
        var editor = Edit(parameters => parameters
            .Add(component => component.TextMaxWidth, 720.5)
            .Add(component => component.LineNumbersPadding, 10));

        Assert.Equal("--pmd-editor-text-width:720.5px;--pmd-line-number-gap:10px", editor.Find(".pmd-editor-body").GetAttribute("style"));

        editor.Render(parameters => parameters
            .Add(component => component.TextMaxWidth, 0)
            .Add(component => component.LineNumbersPadding, -1));
        Assert.False(editor.Find(".pmd-editor-body").HasAttribute("style"));
    }

    [Fact(DisplayName = "The line spacing goes to the page, which measures the font, when the editor starts and when it changes")]
    public void LineSpacing_ReachesPage()
    {
        var editor = Edit(parameters => parameters.Add(component => component.LineSpacing, 1.25));

        Assert.Equal(1.25, Assert.IsType<object[]>(Assert.Single(_module.Invocations["init"]).Arguments[6])[1]);

        editor.Render(parameters => parameters.Add(component => component.LineSpacing, 1.25));
        Assert.Empty(_module.Invocations["lineSpacing"]);

        editor.Render(parameters => parameters.Add(component => component.LineSpacing, double.NaN));
        Assert.Equal(0.0, Assert.Single(_module.Invocations["lineSpacing"]).Arguments[1]);
    }
}

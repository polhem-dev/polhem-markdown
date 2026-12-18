using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Polhem.Markdown.Blazor.UnitTests;

// The editor's side of expanding and shrinking the selection (polhem-dev/polhem-markdown#238). The keys are the page's,
// tested in tests/js/editor-expand-selection.test.mjs. The ranges themselves are tested in SelectionScopesTests.
public class MarkdownEditorExpandSelectionTests : BunitContext
{
    private const string ModulePath = "./_content/Polhem.Markdown.Blazor/polhem-markdown-editor.js";

    // The text as the host has it, with \r\n, and the caret in "offline" as an offset in the textarea's text, with \n.
    private const string Text = "## Install\r\n\r\nIt works offline,\r\nwith your model. Really.\r\n";
    private const int Caret = 24;

    private readonly BunitJSModuleInterop _module;

    public MarkdownEditorExpandSelectionTests()
    {
        _module = JSInterop.SetupModule(ModulePath);
        _module.Mode = JSRuntimeMode.Loose;
        SetRendererInfo(new RendererInfo("Server", isInteractive: true));
    }

    private IRenderedComponent<MarkdownEditor> Edit(bool readOnly = false) =>
        Render<MarkdownEditor>(parameters =>
        {
            parameters.Add(editor => editor.Markdown, Text);
            parameters.Add(editor => editor.IsReadOnly, readOnly);
        });

    [Fact(DisplayName = "Expanding grows the selection a level at a time, and shrinking goes back the same way to the caret")]
    public async Task ExpandThenShrink()
    {
        var editor = Edit();
        await editor.InvokeAsync(() => editor.Instance.OnSelectionChangedAsync(Caret, Caret));

        var expanded = new List<string>();
        for (var i = 0; i < 4; i++)
        {
            await editor.InvokeAsync(() => editor.Instance.ExpandSelectionAsync());
            expanded.Add(editor.Instance.SelectedText);
        }
        Assert.Equal(
            [
                "offline",
                "It works offline,\r\nwith your model.",
                "It works offline,\r\nwith your model. Really.",
                "## Install\r\n\r\nIt works offline,\r\nwith your model. Really.",
            ],
            expanded);

        var shrunk = new List<string>();
        for (var i = 0; i < 3; i++)
        {
            await editor.InvokeAsync(() => editor.Instance.ShrinkSelectionAsync());
            shrunk.Add(editor.Instance.SelectedText);
        }
        Assert.Equal(["It works offline,\r\nwith your model. Really.", "It works offline,\r\nwith your model.", "offline"], shrunk);
        await editor.InvokeAsync(() => editor.Instance.ShrinkSelectionAsync());
        Assert.Equal((Caret + 2, 0), (editor.Instance.SelectionStart, editor.Instance.SelectionLength));
    }

    [Fact(DisplayName = "The page is asked to select each new range, in the textarea's text")]
    public async Task Expand_SelectsInPage()
    {
        var editor = Edit();
        await editor.InvokeAsync(() => editor.Instance.OnSelectionChangedAsync(Caret, Caret));

        await editor.InvokeAsync(() => editor.Instance.ExpandSelectionAsync());

        var select = Assert.Single(_module.Invocations["select"]);
        Assert.Equal([21, 28], select.Arguments.Skip(1).Cast<int>());
    }

    [Fact(DisplayName = "Shrinking does nothing once the selection has changed in another way")]
    public async Task Shrink_AfterOtherChange_DoesNothing()
    {
        var editor = Edit();
        await editor.InvokeAsync(() => editor.Instance.OnSelectionChangedAsync(Caret, Caret));
        await editor.InvokeAsync(() => editor.Instance.ExpandSelectionAsync());

        await editor.InvokeAsync(() => editor.Instance.OnSelectionChangedAsync(0, 2));
        await editor.InvokeAsync(() => editor.Instance.ShrinkSelectionAsync());

        Assert.Equal((0, 2), (editor.Instance.SelectionStart, editor.Instance.SelectionLength));
        Assert.Single(_module.Invocations["select"]);
    }

    [Fact(DisplayName = "Expanding works when the editor is read-only, and does nothing when the whole text is selected")]
    public async Task Expand_ReadOnly_AndWholeText()
    {
        var editor = Edit(readOnly: true);
        await editor.InvokeAsync(() => editor.Instance.OnSelectionChangedAsync(Caret, Caret));

        await editor.InvokeAsync(() => editor.Instance.ExpandSelectionAsync());
        Assert.Equal("offline", editor.Instance.SelectedText);

        await editor.InvokeAsync(() => editor.Instance.OnSelectionChangedAsync(0, Text.Length - 4));
        await editor.InvokeAsync(() => editor.Instance.ExpandSelectionAsync());
        Assert.Single(_module.Invocations["select"]);
    }

    [Fact(DisplayName = "The keys' commands answer an edit that only selects, and shrinking answers the selection before")]
    public void Command_ExpandAndShrink_OnlySelect()
    {
        var editor = Edit();
        var bridge = new MarkdownEditorBridge(editor.Instance);

        Assert.Equal([Caret, 0, "", 21, 7], bridge.Command("expandSelection", 0, Caret, 0, null));
        Assert.Equal([21, 0, "", 12, 34], bridge.Command("expandSelection", 0, 21, 7, null));
        Assert.Equal([12, 0, "", 21, 7], bridge.Command("shrinkSelection", 0, 12, 34, null));
        Assert.Equal([21, 0, "", Caret, 0], bridge.Command("shrinkSelection", 0, 21, 7, null));
        Assert.Null(bridge.Command("shrinkSelection", 0, Caret, 0, null));
    }

    [Fact(DisplayName = "The keys and the methods share what shrinking goes back to")]
    public async Task Command_AndMethods_ShareHistory()
    {
        var editor = Edit();
        var bridge = new MarkdownEditorBridge(editor.Instance);
        bridge.Command("expandSelection", 0, Caret, 0, null);
        await editor.InvokeAsync(() => editor.Instance.OnSelectionChangedAsync(21, 28));

        await editor.InvokeAsync(() => editor.Instance.ShrinkSelectionAsync());

        Assert.Equal((Caret + 2, 0), (editor.Instance.SelectionStart, editor.Instance.SelectionLength));
    }

    [Theory(DisplayName = "A range from the page outside the text, or of an earlier text, is ignored")]
    [InlineData(0, -1, 0)]
    [InlineData(0, 0, -1)]
    [InlineData(0, 56, 0)]
    [InlineData(0, 50, 6)]
    [InlineData(1, Caret, 0)]
    public void Command_BadRange_IsIgnored(int version, int start, int length)
    {
        var editor = Edit();
        var bridge = new MarkdownEditorBridge(editor.Instance);

        Assert.Null(bridge.Command("expandSelection", version, start, length, null));
    }
}

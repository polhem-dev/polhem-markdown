using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Polhem.Markdown.Blazor.UnitTests;

// The editor's side of the Edit commands and the caret. The page's side, which uses the clipboard, is tested in
// tests/js/editor-clipboard.test.mjs.
public class MarkdownEditorEditCommandTests : BunitContext
{
    private const string ModulePath = "./_content/Polhem.Markdown.Blazor/polhem-markdown-editor.js";

    private readonly BunitJSModuleInterop _module;

    public MarkdownEditorEditCommandTests()
    {
        _module = JSInterop.SetupModule(ModulePath);
        _module.Mode = JSRuntimeMode.Loose;
        SetRendererInfo(new RendererInfo("Server", isInteractive: true));
    }

    private IRenderedComponent<MarkdownEditor> Edit(string markdown, bool readOnly = false, Action? selectionChanged = null) =>
        Render<MarkdownEditor>(parameters =>
        {
            parameters.Add(editor => editor.Markdown, markdown);
            parameters.Add(editor => editor.IsReadOnly, readOnly);
            if (selectionChanged is not null)
            {
                parameters.Add(editor => editor.SelectionChanged, selectionChanged);
            }
        });

    [Fact(DisplayName = "Cut, copy and paste ask the page, and answer what it did")]
    public async Task Clipboard_AsksPage()
    {
        _module.Setup<bool>("copy", invocation => (bool)invocation.Arguments[1]!).SetResult(true);
        _module.Setup<bool>("copy", invocation => !(bool)invocation.Arguments[1]!).SetResult(false);
        _module.Setup<bool>("paste", _ => true).SetResult(true);
        var editor = Edit("text");

        Assert.True(await editor.InvokeAsync(() => editor.Instance.CutAsync()));
        Assert.False(await editor.InvokeAsync(() => editor.Instance.CopyAsync()));
        Assert.True(await editor.InvokeAsync(() => editor.Instance.PasteAsync()));
        Assert.Equal([true, false], _module.Invocations["copy"].Select(call => (bool)call.Arguments[1]!));
    }

    [Fact(DisplayName = "A read-only editor copies, but neither cuts nor pastes")]
    public async Task ReadOnly_CopiesOnly()
    {
        _module.Setup<bool>("copy", _ => true).SetResult(true);
        var editor = Edit("text", readOnly: true);

        Assert.False(await editor.InvokeAsync(() => editor.Instance.CutAsync()));
        Assert.False(await editor.InvokeAsync(() => editor.Instance.PasteAsync()));
        Assert.True(await editor.InvokeAsync(() => editor.Instance.CopyAsync()));
        Assert.Single(_module.Invocations["copy"]);
        Assert.Empty(_module.Invocations["paste"]);
    }

    [Fact(DisplayName = "Select all takes the selection the page answers, in the host's text")]
    public async Task SelectAll_TakesSelection()
    {
        _module.Setup<int[]?>("selectAll", _ => true).SetResult([0, 4]);
        var changes = 0;
        var editor = Edit("a\r\nbc", selectionChanged: () => changes++);

        await editor.InvokeAsync(() => editor.Instance.SelectAllAsync());

        Assert.Equal((0, 5), (editor.Instance.SelectionStart, editor.Instance.SelectionLength));
        Assert.Equal(5, editor.Instance.CaretOffset);
        Assert.Equal(1, changes);
    }

    [Fact(DisplayName = "The caret is the end of the selection, or its start after selecting backwards, which is a change")]
    public async Task CaretOffset_FollowsDirection()
    {
        var changes = 0;
        var editor = Edit("a\r\nbcd", selectionChanged: () => changes++);

        await editor.InvokeAsync(() => editor.Instance.OnSelectionChangedAsync(2, 4, backward: false));
        Assert.Equal(5, editor.Instance.CaretOffset);
        await editor.InvokeAsync(() => editor.Instance.OnSelectionChangedAsync(2, 4, backward: true));
        Assert.Equal(3, editor.Instance.CaretOffset);
        Assert.Equal(2, changes);

        // A selection made from code has the caret at its end.
        await editor.InvokeAsync(() => editor.Instance.SelectAsync(0, 1));
        Assert.Equal(1, editor.Instance.CaretOffset);
    }
}

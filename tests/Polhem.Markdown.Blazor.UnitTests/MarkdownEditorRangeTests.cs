using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Polhem.Markdown.Blazor.UnitTests;

// The editor's side of the selection, changes from code, range marks and previews. The page's side, which makes the
// changes and draws the marks, is tested in tests/js/editor-ranges.test.mjs.
public class MarkdownEditorRangeTests : BunitContext
{
    private const string ModulePath = "./_content/Polhem.Markdown.Blazor/polhem-markdown-editor.js";

    private readonly BunitJSModuleInterop _module;

    public MarkdownEditorRangeTests()
    {
        _module = JSInterop.SetupModule(ModulePath);
        _module.Mode = JSRuntimeMode.Loose;
        SetRendererInfo(new RendererInfo("Server", isInteractive: true));
    }

    private IRenderedComponent<MarkdownEditor> Edit(string markdown, Action? selectionChanged = null) =>
        Render<MarkdownEditor>(parameters =>
        {
            parameters.Add(editor => editor.Markdown, markdown);
            if (selectionChanged is not null)
            {
                parameters.Add(editor => editor.SelectionChanged, selectionChanged);
            }
        });

    [Fact(DisplayName = "The selection the page reports is given in the host's text, with its line breaks")]
    public async Task Selection_Reported_InHostText()
    {
        var changes = 0;
        var editor = Edit("a\r\nbc\r\nd", () => changes++);

        await editor.InvokeAsync(() => editor.Instance.OnSelectionChangedAsync(1, 4));
        await editor.InvokeAsync(() => editor.Instance.OnSelectionChangedAsync(1, 4));

        Assert.Equal(1, editor.Instance.SelectionStart);
        Assert.Equal(4, editor.Instance.SelectionLength);
        Assert.Equal("\r\nbc", editor.Instance.SelectedText);
        Assert.Equal(1, changes);
    }

    [Fact(DisplayName = "Selecting sends the range in the textarea's text, and tells the host once")]
    public async Task Select_SendsTextareaRange()
    {
        var changes = 0;
        var editor = Edit("a\r\nbc", () => changes++);

        await editor.InvokeAsync(() => editor.Instance.SelectAsync(3, 2));

        var select = Assert.Single(_module.Invocations["select"]);
        Assert.Equal([2, 4], select.Arguments.Skip(1).Cast<int>());
        Assert.Equal(3, editor.Instance.SelectionStart);
        Assert.Equal("bc", editor.Instance.SelectedText);
        Assert.Equal(1, changes);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => editor.InvokeAsync(() => editor.Instance.SelectAsync(4, 2)));
    }

    [Fact(DisplayName = "Replacements go to the page in order, in the textarea's text, with the version they are for")]
    public async Task Replace_SendsOrderedChanges()
    {
        _module.Setup<int[]?>("replace", _ => true).SetResult([3, 3]);
        var editor = Edit("one\r\ntwo");
        await editor.InvokeAsync(() => editor.Instance.ApplyEditAsync(2, 0, 0, "", more: false));

        var made = await editor.InvokeAsync(() => editor.Instance.ReplaceAsync(
            [new MarkdownReplacement(5, 3, "2\r\n"), new MarkdownReplacement(0, 3, "1")]));

        Assert.True(made);
        var replace = Assert.Single(_module.Invocations["replace"]);
        Assert.Equal(2, replace.Arguments[1]);
        var changes = Assert.IsType<object[][]>(replace.Arguments[2]);
        Assert.Equal([0, 3, "1"], changes[0]);
        Assert.Equal([4, 7, "2\n"], changes[1]);
        Assert.Equal(3, editor.Instance.SelectionStart);
    }

    [Fact(DisplayName = "A replacement the page refuses is reported as not made, and overlapping ones are refused before it")]
    public async Task Replace_Refused_ReturnsFalse()
    {
        _module.Setup<int[]?>("replace", _ => true).SetResult(null);
        var editor = Edit("abc");

        Assert.False(await editor.InvokeAsync(() => editor.Instance.ReplaceAsync(0, 1, "x")));
        await Assert.ThrowsAsync<ArgumentException>(() => editor.InvokeAsync(() => editor.Instance.ReplaceAsync(
            [new MarkdownReplacement(0, 2, "x"), new MarkdownReplacement(1, 1, "y")])));
        Assert.Single(_module.Invocations["replace"]);
    }

    [Fact(DisplayName = "A mark that colors the text goes to the page with its style, as the Avalonia editor's does")]
    public void AddMark_Foreground_SendsStyle()
    {
        var editor = Edit("one two");

        var mark = editor.Instance.AddMark(4, 3, MarkdownRangeMarkStyle.Foreground, "#e5484d");

        Assert.Equal(MarkdownRangeMarkStyle.Foreground, mark.Style);
        Assert.Equal(3, (int)MarkdownRangeMarkStyle.Foreground);
        Assert.Equal(3, Assert.Single(_module.Invocations["addMark"]).Arguments[5]);
    }

    [Fact(DisplayName = "A mark goes to the page with its color, and moves with the edits the page sends")]
    public async Task AddMark_MovesWithEdits()
    {
        var editor = Edit("a\r\nbc d");

        var mark = editor.Instance.AddMark(3, 2, MarkdownRangeMarkStyle.Underline, "rgb(255 0 0 / 50%)", owner: "spell");

        var add = Assert.Single(_module.Invocations["addMark"]);
        Assert.Equal([1, 0, 2, 4, (int)MarkdownRangeMarkStyle.Underline], add.Arguments.Skip(1).Take(5).Cast<int>());
        Assert.Equal("rgb(255 0 0 / 50%)", add.Arguments[6]);

        // Typing at the start of the range is outside it, and typing inside it is part of it.
        await editor.InvokeAsync(() => editor.Instance.ApplyEditAsync(1, 2, 0, ">", more: false));
        await editor.InvokeAsync(() => editor.Instance.ApplyEditAsync(2, 4, 0, "x", more: false));

        Assert.Equal((4, 3), (mark.Start, mark.Length));
        Assert.Same(mark, Assert.Single(editor.Instance.Marks));
    }

    [Fact(DisplayName = "A mark goes when its text is deleted, keeping where it was")]
    public async Task Mark_TextDeleted_Removed()
    {
        var editor = Edit("abc def");
        var mark = editor.Instance.AddMark(4, 3, MarkdownRangeMarkStyle.Background, "#ffd70080");

        await editor.InvokeAsync(() => editor.Instance.ApplyEditAsync(1, 3, 4, "", more: false));

        Assert.True(mark.IsRemoved);
        Assert.Equal((3, 0), (mark.Start, mark.Length));
        Assert.Empty(editor.Instance.Marks);
    }

    [Fact(DisplayName = "Marks are removed one by one, by owner, all together, and when the host sets a text")]
    public void Marks_Removed()
    {
        var editor = Edit("abcdef");
        var first = editor.Instance.AddMark(0, 1, MarkdownRangeMarkStyle.Background, "red", owner: "a");
        var second = editor.Instance.AddMark(1, 1, MarkdownRangeMarkStyle.Background, "red", owner: "b");
        var third = editor.Instance.AddMark(2, 1, MarkdownRangeMarkStyle.Background, "red", owner: "b");

        Assert.True(editor.Instance.RemoveMark(first));
        Assert.False(editor.Instance.RemoveMark(first));
        editor.Instance.ClearMarks("b");
        Assert.True(second.IsRemoved && third.IsRemoved);
        Assert.Equal([[1], [2, 3]], _module.Invocations["removeMarks"].Select(call => (int[])call.Arguments[1]!));

        var fourth = editor.Instance.AddMark(0, 1, MarkdownRangeMarkStyle.Background, "red");
        editor.Render(parameters => parameters.Add(editor => editor.Markdown, "xyz"));
        Assert.True(fourth.IsRemoved);
    }

    [Theory(DisplayName = "A mark's color may not hold what would end its declaration or its attribute")]
    [InlineData("")]
    [InlineData("red; color: blue")]
    [InlineData("red\" onclick=\"x")]
    [InlineData("url(javascript:x)")]
    public void AddMark_UnsafeColor_Throws(string color)
    {
        var editor = Edit("abc");

        Assert.Throws<ArgumentException>(() => editor.Instance.AddMark(0, 1, MarkdownRangeMarkStyle.Background, color));
    }

    [Theory(DisplayName = "A mark moves with an edit as the Avalonia editor's marks do")]
    [InlineData(2, 4, 2, 0, 1, 3, 5)] // Typed where it starts: outside it.
    [InlineData(2, 4, 4, 0, 1, 2, 4)] // Typed where it ends: outside it.
    [InlineData(2, 4, 3, 0, 1, 2, 5)] // Typed inside it: part of it.
    [InlineData(2, 4, 2, 1, 3, 2, 6)] // A replacement starting where it starts: part of it.
    [InlineData(2, 6, 4, 4, 1, 2, 4)] // A replacement from inside it to past it: cut where it starts.
    [InlineData(2, 6, 0, 4, 1, 1, 3)] // A replacement from before it to inside it: the rest moves after the new text.
    [InlineData(5, 6, 0, 2, 0, 3, 4)] // A deletion before it: it moves back.
    public void Mark_Move_FollowsRule(int start, int end, int at, int removed, int inserted, int newStart, int newEnd)
    {
        var editor = Edit(new string('x', 20));
        var mark = editor.Instance.AddMark(start, end - start, MarkdownRangeMarkStyle.Background, "red");

        mark.Move(at, removed, inserted);

        Assert.Equal((newStart, newEnd), (mark.TextStart, mark.TextEnd));
    }

    [Fact(DisplayName = "A preview follows what the page reports, and the text without it leaves the proposed text out")]
    public async Task Preview_FollowsReports()
    {
        _module.Setup<int[]?>("previewReplace", _ => true).SetResult([4, 4]);
        var editor = Edit("say hi there");
        var preview = await editor.InvokeAsync(() => editor.Instance.PreviewReplaceAsync(4, 2, "hello"));

        Assert.NotNull(preview);
        var call = Assert.Single(_module.Invocations["previewReplace"]);
        Assert.Equal([1, 0, 4, 6], call.Arguments.Skip(1).Take(4).Cast<int>());
        Assert.Equal("hello", call.Arguments[5]);

        // The page inserts the proposed text and reports it.
        await editor.InvokeAsync(() => editor.Instance.ApplyEditAsync(1, 6, 0, "hello", more: false));
        editor.Instance.OnPreviewChanged(preview.Id, 0, 4, 2, 5);
        Assert.True(preview.IsPending);
        Assert.Equal((4, 2, 6), (preview.Start, preview.Length, preview.ProposedStart));
        Assert.Equal("say hi there", editor.Instance.GetMarkdownWithoutPreview());
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => editor.InvokeAsync(() => editor.Instance.PreviewReplaceAsync(0, 1, "x")));

        var changes = new List<bool>();
        preview.PendingChanged += (_, _) => changes.Add(preview.IsPending);
        editor.Instance.OnPreviewChanged(preview.Id, 1, 4, 2, 5);
        editor.Instance.OnPreviewChanged(preview.Id, 0, 4, 2, 5);
        editor.Instance.OnPreviewChanged(preview.Id, 2, 4, 2, 5);
        editor.Instance.OnPreviewChanged(preview.Id, 0, 4, 2, 5);

        Assert.Equal([false, true, false], changes);
        Assert.False(preview.IsPending);
    }

    [Fact(DisplayName = "Accepting asks the page to resolve the preview, and a preview no longer pending is not sent")]
    public async Task Preview_Accept_ResolvesInPage()
    {
        _module.Setup<int[]?>("previewReplace", _ => true).SetResult([4, 4]);
        _module.Setup<int[]?>("resolvePreview", _ => true).SetResult([9, 9]);
        var editor = Edit("say hi there");
        var preview = (await editor.InvokeAsync(() => editor.Instance.PreviewReplaceAsync(4, 2, "hello")))!;

        Assert.True(await editor.InvokeAsync(preview.AcceptAsync));
        var resolve = Assert.Single(_module.Invocations["resolvePreview"]);
        Assert.Equal(preview.Id, resolve.Arguments[1]);
        Assert.True(Assert.IsType<bool>(resolve.Arguments[2]));

        editor.Instance.OnPreviewChanged(preview.Id, 2, 4, 2, 5);
        Assert.False(await editor.InvokeAsync(preview.RejectAsync));
        Assert.Single(_module.Invocations["resolvePreview"]);
    }

    [Fact(DisplayName = "Setting a text ends the preview and tells the host")]
    public async Task Preview_TextSet_Ends()
    {
        _module.Setup<int[]?>("previewReplace", _ => true).SetResult([0, 0]);
        var editor = Edit("abc");
        var preview = (await editor.InvokeAsync(() => editor.Instance.PreviewReplaceAsync(0, 1, "x")))!;
        var ended = false;
        preview.PendingChanged += (_, _) => ended = !preview.IsPending;

        editor.Render(parameters => parameters.Add(editor => editor.Markdown, "xyz"));

        Assert.True(ended);
    }

    [Fact(DisplayName = "The bounds of a range come back from the page as a box, or none when it is out of view")]
    public async Task GetTextBounds_ConvertsBox()
    {
        _module.Setup<double[]?>("textBounds", call => (int)call.Arguments[1]! == 0).SetResult([10.5, 20, 30, 18]);
        _module.Setup<double[]?>("textBounds", call => (int)call.Arguments[1]! == 1).SetResult(null);
        var editor = Edit("abc");

        Assert.Equal(new MarkdownTextBounds(10.5, 20, 30, 18), await editor.InvokeAsync(() => editor.Instance.GetTextBoundsAsync(0, 2)));
        Assert.Null(await editor.InvokeAsync(() => editor.Instance.GetTextBoundsAsync(1, 0)));
    }

    [Fact(DisplayName = "The page reports the view only while the host listens")]
    public async Task ViewChanged_WatchedWhileSet()
    {
        var editor = Edit("abc");
        var views = 0;

        editor.Render(parameters => parameters.Add(editor => editor.ViewChanged, () => views++));
        await editor.InvokeAsync(() => editor.Instance.OnViewChangedAsync());

        Assert.Equal(1, views);
        Assert.True(Assert.IsType<bool>(Assert.Single(_module.Invocations["watchView"]).Arguments[1]));
    }
}

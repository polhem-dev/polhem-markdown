using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Polhem.Markdown.Blazor.UnitTests;

// The editor's side of find and replace: the matches, the find bar and replacing. The page's side, which draws the
// matches, selects them and takes the keys, is tested in tests/js/editor-find.test.mjs.
public class MarkdownEditorFindTests : BunitContext
{
    private const string ModulePath = "./_content/Polhem.Markdown.Blazor/polhem-markdown-editor.js";

    private readonly BunitJSModuleInterop _module;

    public MarkdownEditorFindTests()
    {
        _module = JSInterop.SetupModule(ModulePath);
        _module.Mode = JSRuntimeMode.Loose;
        SetRendererInfo(new RendererInfo("Server", isInteractive: true));
    }

    private IRenderedComponent<MarkdownEditor> Edit(
        string markdown, Action<ComponentParameterCollectionBuilder<MarkdownEditor>>? parameters = null) =>
        Render<MarkdownEditor>(builder =>
        {
            builder.Add(editor => editor.Markdown, markdown);
            parameters?.Invoke(builder);
        });

    // The matches the page was last sent, as (start, end) in the textarea's text, the current one and whether it was
    // selected.
    private (List<(int Start, int End)> Matches, int Current, bool Select) LastShown()
    {
        var call = _module.Invocations["showFind"][^1];
        var flat = Assert.IsType<int[]>(call.Arguments[2]);
        var matches = flat.Chunk(2).Select(pair => (pair[0], pair[1])).ToList();
        return (matches, (int)call.Arguments[3]!, (bool)call.Arguments[4]!);
    }

    [Fact(DisplayName = "A find sends every match to the page and selects the first one at or after the selection")]
    public async Task Find_SendsMatches_SelectsFromSelection()
    {
        _module.Setup<int[]?>("showFind", _ => true).SetResult([8, 11]);
        var editor = Edit("cat dog cat\r\ncat");
        await editor.InvokeAsync(() => editor.Instance.OnSelectionChangedAsync(5, 5));

        var count = await editor.InvokeAsync(() => editor.Instance.FindAsync("cat"));

        Assert.Equal(3, count);
        var (matches, current, select) = LastShown();
        Assert.Equal([(0, 3), (8, 11), (12, 15)], matches);
        Assert.Equal(1, current);
        Assert.True(select);
        Assert.Equal(2, editor.Instance.CurrentFindMatch);
        Assert.Equal(3, editor.Instance.FindMatchCount);
        Assert.Equal("cat", editor.Instance.SelectedText);
    }

    [Fact(DisplayName = "A find matches case, whole words and regular expressions as the Avalonia editor's does")]
    public async Task Find_Options_FollowTextFinder()
    {
        var editor = Edit("Cat cats cat");

        Assert.Equal(3, await editor.InvokeAsync(() => editor.Instance.FindAsync("cat")));
        Assert.Equal(1, await editor.InvokeAsync(() => editor.Instance.FindAsync("cat", MarkdownFindOptions.MatchCase | MarkdownFindOptions.WholeWord)));
        Assert.Equal(3, await editor.InvokeAsync(() => editor.Instance.FindAsync("^c|c(?=a)", MarkdownFindOptions.RegularExpression)));
        await Assert.ThrowsAnyAsync<ArgumentException>(() =>
            editor.InvokeAsync(() => editor.Instance.FindAsync("(", MarkdownFindOptions.RegularExpression)));
    }

    [Fact(DisplayName = "Next and previous go round the matches, and from the selection once it moved off the current one")]
    public async Task Step_WrapsAndFollowsSelection()
    {
        var editor = Edit("a1 a2 a3");
        await editor.InvokeAsync(() => editor.Instance.FindAsync("a"));

        Assert.True(await editor.InvokeAsync(() => editor.Instance.FindPreviousAsync()));
        Assert.Equal(3, editor.Instance.CurrentFindMatch);
        Assert.True(await editor.InvokeAsync(() => editor.Instance.FindNextAsync()));
        Assert.Equal(1, editor.Instance.CurrentFindMatch);

        // The user clicks into the second match's line, after it: no match is current, and the next one is the third.
        await editor.InvokeAsync(() => editor.Instance.OnSelectionChangedAsync(5, 5));
        Assert.Equal(0, editor.Instance.CurrentFindMatch);
        Assert.Equal(-1, LastShown().Current);
        Assert.True(await editor.InvokeAsync(() => editor.Instance.FindNextAsync()));
        Assert.Equal(3, editor.Instance.CurrentFindMatch);
    }

    [Fact(DisplayName = "The matches are found again with the colors after an edit, and the one the selection is on stays current")]
    public async Task Edit_FindsAgainAfterScan()
    {
        _module.Setup<int[]?>("showFind", _ => true).SetResult([0, 2]);
        var editor = Edit("ab ab");
        await editor.InvokeAsync(() => editor.Instance.FindAsync("ab"));

        await editor.InvokeAsync(() => editor.Instance.ApplyEditAsync(1, 5, 0, " ab", more: false));
        Assert.Equal(2, editor.Instance.FindMatchCount);
        await editor.InvokeAsync(() => editor.Instance.PendingScan);

        Assert.Equal(3, editor.Instance.FindMatchCount);
        var (matches, current, select) = LastShown();
        Assert.Equal([(0, 2), (3, 5), (6, 8)], matches);
        Assert.Equal(0, current);
        Assert.False(select);
        Assert.Equal(1, Assert.IsType<int>(_module.Invocations["showFind"][^1].Arguments[1]));
    }

    [Fact(DisplayName = "Replacing the current match sends one change, with a regular expression's groups, then selects the next match")]
    public async Task ReplaceCurrent_ReplacesThenSelectsNext()
    {
        _module.Setup<int[]?>("replace", _ => true).SetResult([7, 7]);
        var editor = Edit("x=1; y=2;");
        await editor.InvokeAsync(() => editor.Instance.FindAsync(@"(\w)=(\d)", MarkdownFindOptions.RegularExpression));

        Assert.True(await editor.InvokeAsync(() => editor.Instance.ReplaceCurrentMatchAsync("$2=$1")));

        var replace = Assert.Single(_module.Invocations["replace"]);
        var change = Assert.Single(Assert.IsType<object[][]>(replace.Arguments[2]));
        Assert.Equal([0, 3, "1=x"], change);

        // The edit arrives from the page: the next match is selected at once, without waiting for the scan.
        await editor.InvokeAsync(() => editor.Instance.ApplyEditAsync(1, 0, 3, "1=x", more: false));
        var (matches, current, select) = LastShown();
        Assert.Equal([(5, 8)], matches);
        Assert.Equal(0, current);
        Assert.True(select);
    }

    [Fact(DisplayName = "With no match current, replacing selects the next match and replaces nothing")]
    public async Task ReplaceCurrent_NoCurrent_SelectsNext()
    {
        var editor = Edit("a b a");
        await editor.InvokeAsync(() => editor.Instance.FindAsync("a"));
        await editor.InvokeAsync(() => editor.Instance.OnSelectionChangedAsync(2, 2));

        Assert.False(await editor.InvokeAsync(() => editor.Instance.ReplaceCurrentMatchAsync("z")));

        Assert.Empty(_module.Invocations["replace"]);
        Assert.Equal(2, editor.Instance.CurrentFindMatch);
    }

    [Fact(DisplayName = "Replacing every match is one change in the textarea's text; a read-only editor replaces nothing")]
    public async Task ReplaceAll_OneChange_NotWhenReadOnly()
    {
        _module.Setup<int[]?>("replace", _ => true).SetResult([0, 0]);
        var editor = Edit("a\r\na\r\nb");
        await editor.InvokeAsync(() => editor.Instance.FindAsync("a"));

        Assert.Equal(2, await editor.InvokeAsync(() => editor.Instance.ReplaceAllMatchesAsync("x\r\ny")));

        var changes = Assert.IsType<object[][]>(Assert.Single(_module.Invocations["replace"]).Arguments[2]);
        Assert.Equal([0, 1, "x\ny"], changes[0]);
        Assert.Equal([2, 3, "x\ny"], changes[1]);

        editor.Render(parameters => parameters.Add(component => component.IsReadOnly, true));
        Assert.Equal(0, await editor.InvokeAsync(() => editor.Instance.ReplaceAllMatchesAsync("x")));
        Assert.False(await editor.InvokeAsync(() => editor.Instance.ReplaceCurrentMatchAsync("x")));
        Assert.Single(_module.Invocations["replace"]);
    }

    [Fact(DisplayName = "Opening find renders the bar over the text, finds its text and focuses it; closing takes it away")]
    public async Task OpenFind_RendersBar_CloseRemovesIt()
    {
        var editor = Edit("one two one");

        await editor.InvokeAsync(() => editor.Instance.OpenFindAsync("one"));

        var bar = editor.Find(".pmd-editor-body > .pmd-editor-find");
        Assert.Equal("search", bar.GetAttribute("role"));
        Assert.Equal("one", editor.Find(".pmd-editor-find-field").GetAttribute("value"));
        Assert.Equal("Find", editor.Find(".pmd-editor-find-field").GetAttribute("placeholder"));
        Assert.Equal("1/2", editor.Find(".pmd-editor-find-count").TextContent);
        Assert.Empty(editor.FindAll(".pmd-editor-find-replace"));
        Assert.True(editor.Instance.IsFindOpen);
        Assert.False(editor.Instance.IsReplaceOpen);
        Assert.False(Assert.IsType<bool>(Assert.Single(_module.Invocations["focusFind"]).Arguments[1]));

        await editor.InvokeAsync(() => editor.Instance.CloseFindAsync());

        Assert.Empty(editor.FindAll(".pmd-editor-find"));
        Assert.False(editor.Instance.IsFindOpen);
        Assert.Equal(0, editor.Instance.FindMatchCount);
        Assert.Single(_module.Invocations["endFind"]);
    }

    [Fact(DisplayName = "Typing in the bar finds as it goes, its buttons turn options on, and an invalid pattern is marked")]
    public async Task Bar_TypingAndOptions_Find()
    {
        var editor = Edit("Word word words");
        await editor.InvokeAsync(() => editor.Instance.OpenFindAsync());

        await editor.Find(".pmd-editor-find-field").InputAsync(new ChangeEventArgs { Value = "word" });
        Assert.Equal(3, editor.Instance.FindMatchCount);

        await editor.Find("button[aria-label='Match case']").ClickAsync(new());
        await editor.Find("button[aria-label='Match whole word']").ClickAsync(new());
        Assert.Equal(1, editor.Instance.FindMatchCount);
        Assert.Equal("true", editor.Find("button[aria-label='Match case']").GetAttribute("aria-pressed"));
        Assert.Equal("1/1", editor.Find(".pmd-editor-find-count").TextContent);

        await editor.Find("button[aria-label='Use regular expression']").ClickAsync(new());
        await editor.Find(".pmd-editor-find-field").InputAsync(new ChangeEventArgs { Value = "wo(" });
        var field = editor.Find(".pmd-editor-find-field");
        Assert.Contains("pmd-editor-find-invalid", field.ClassList);
        Assert.Equal("true", field.GetAttribute("aria-invalid"));
        Assert.Equal("0/0", editor.Find(".pmd-editor-find-count").TextContent);

        await editor.Find(".pmd-editor-find-field").InputAsync(new ChangeEventArgs { Value = "wor." });
        Assert.DoesNotContain("pmd-editor-find-invalid", editor.Find(".pmd-editor-find-field").ClassList);
        Assert.Equal(1, editor.Instance.FindMatchCount);
    }

    [Fact(DisplayName = "The replace row replaces from the bar, and a read-only editor opens find only")]
    public async Task Bar_ReplaceRow()
    {
        _module.Setup<int[]?>("replace", _ => true).SetResult([0, 0]);
        var editor = Edit("a a");
        await editor.InvokeAsync(() => editor.Instance.OpenReplaceAsync("a"));

        Assert.True(editor.Instance.IsReplaceOpen);
        Assert.True(Assert.IsType<bool>(Assert.Single(_module.Invocations["focusFind"]).Arguments[1]));
        await editor.Find(".pmd-editor-find-replace").InputAsync(new ChangeEventArgs { Value = "b" });
        await editor.Find("button[aria-label='Replace all']").ClickAsync(new());
        var changes = Assert.IsType<object[][]>(Assert.Single(_module.Invocations["replace"]).Arguments[2]);
        Assert.Equal(["b", "b"], changes.Select(change => change[2]));

        editor.Render(parameters => parameters.Add(component => component.IsReadOnly, true));
        Assert.False(editor.Instance.IsReplaceOpen);
        Assert.Empty(editor.FindAll(".pmd-editor-find-replace"));
        await editor.InvokeAsync(() => editor.Instance.OpenReplaceAsync());
        Assert.False(editor.Instance.IsReplaceOpen);
    }

    [Fact(DisplayName = "The keys the page catches open the bar with the selection, go through the matches and close it")]
    public async Task FindKeys_FromPage()
    {
        var editor = Edit("a.b a.b");

        await editor.InvokeAsync(() => editor.Instance.OnFindKeyAsync("open", "a.b"));
        Assert.Equal("a.b", editor.Find(".pmd-editor-find-field").GetAttribute("value"));
        Assert.Equal(2, editor.Instance.FindMatchCount);

        await editor.InvokeAsync(() => editor.Instance.OnFindKeyAsync("next", null));
        Assert.Equal(2, editor.Instance.CurrentFindMatch);

        // With regular expressions on, the selection is found as it is written.
        await editor.Find("button[aria-label='Use regular expression']").ClickAsync(new());
        await editor.InvokeAsync(() => editor.Instance.OnFindKeyAsync("open", "a.b"));
        Assert.Equal(@"a\.b", editor.Find(".pmd-editor-find-field").GetAttribute("value"));

        await editor.InvokeAsync(() => editor.Instance.OnFindKeyAsync("unknown", null));
        await editor.InvokeAsync(() => editor.Instance.OnFindKeyAsync("close", null));
        Assert.False(editor.Instance.IsFindOpen);
    }

    [Fact(DisplayName = "A find from code shows in the bar when it opens, and the bar's labels can be replaced")]
    public async Task FindFromCode_ShowsInBar_Labels()
    {
        var editor = Edit("x", parameters => parameters.Add(component => component.FindBarLabels,
            item => item == MarkdownFindBarItem.Field ? "Rechercher" : null));
        await editor.InvokeAsync(() => editor.Instance.FindAsync("x", MarkdownFindOptions.MatchCase));

        await editor.InvokeAsync(() => editor.Instance.OpenFindAsync());

        Assert.Equal("x", editor.Find(".pmd-editor-find-field").GetAttribute("value"));
        Assert.Equal("true", editor.Find("button[aria-label='Match case']").GetAttribute("aria-pressed"));
        Assert.Equal("Rechercher", editor.Find(".pmd-editor-find-field").GetAttribute("aria-label"));
        Assert.Equal("Next match", editor.Find(".pmd-editor-find-button[title='Next match']").GetAttribute("aria-label"));
    }

    [Fact(DisplayName = "The page is told whether the editor takes the keys of find")]
    public void HandleFindShortcuts_ReachesPage()
    {
        var editor = Edit("x", parameters => parameters.Add(component => component.HandleFindShortcuts, false));

        Assert.False(Assert.IsType<bool>(Assert.IsType<object[]>(Assert.Single(_module.Invocations["init"]).Arguments[6])[0]));

        editor.Render(parameters => parameters.Add(component => component.HandleFindShortcuts, true));
        Assert.True(Assert.IsType<bool>(Assert.Single(_module.Invocations["findKeys"]).Arguments[1]));
    }
}

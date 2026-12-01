using Bunit;
using Microsoft.AspNetCore.Components;

namespace Polhem.Markdown.Blazor.UnitTests;

/// <summary>A table too wide for the viewer opened over the page (polhem-dev/polhem-markdown#157).</summary>
public class TableExpandTests : BunitContext
{
    private const string ModulePath = "./_content/Polhem.Markdown.Blazor/polhem-markdown.js";
    private const string Table = """
        | Name | Link[^1] |
        |---|---|
        | one | [example](https://example.org/) |

        [^1]: A note.
        """;

    private readonly BunitJSModuleInterop _module;

    public TableExpandTests()
    {
        _module = JSInterop.SetupModule(ModulePath);
        _module.SetupVoid("watchTables", _ => true).SetVoidResult();
        _module.SetupVoid("unwatchTables", _ => true).SetVoidResult();
        _module.SetupVoid("openTableView", _ => true).SetVoidResult();
        _module.SetupVoid("closeDialog", _ => true).SetVoidResult();
        _module.SetupVoid("scrollToAnchor", _ => true).SetVoidResult();
    }

    private IRenderedComponent<MarkdownViewer> Show(string markdown, bool expand = true, string? extraClass = null) =>
        Render<MarkdownViewer>(parameters => parameters
            .Add(viewer => viewer.Markdown, markdown)
            .Add(viewer => viewer.ExpandTables, expand)
            .Add(viewer => viewer.Class, extraClass));

    [Fact(DisplayName = "A table is in a frame with the expand button, which the script is asked to show when the table does not fit")]
    public void Table_HasFrameAndButton_ScriptWatches()
    {
        var viewer = Show(Table);

        var frame = viewer.Find("div.pmd > div.pmd-table-frame");
        Assert.NotNull(frame.QuerySelector(":scope > div.pmd-table > table"));
        var button = frame.QuerySelector(":scope > button.pmd-table-expand")!;
        Assert.Equal("button", button.GetAttribute("type"));
        Assert.Equal("Expand table", button.GetAttribute("aria-label"));
        Assert.Equal("Expand table", button.GetAttribute("title"));
        Assert.Single(_module.Invocations["watchTables"]);
    }

    [Fact(DisplayName = "A text with no table loads no script for tables")]
    public void NoTable_NoWatch()
    {
        Show("Just text.");

        Assert.Empty(JSInterop.Invocations);
    }

    [Fact(DisplayName = "With ExpandTables off a table is written as before, and turning it off stops the watching")]
    public void ExpandTablesOff_PlainTable_StopsWatching()
    {
        var viewer = Show(Table);

        viewer.Render(parameters => parameters.Add(component => component.ExpandTables, false));

        Assert.Empty(viewer.FindAll(".pmd-table-frame, .pmd-table-expand"));
        Assert.NotNull(viewer.Find("div.pmd > div.pmd-table > table"));
        Assert.Single(_module.Invocations["unwatchTables"]);
        Assert.Empty(Show(Table, expand: false).FindAll("button.pmd-table-expand"));
    }

    [Fact(DisplayName = "The label of the button can be translated")]
    public void Label_Translates()
    {
        var viewer = Render<MarkdownViewer>(parameters => parameters
            .Add(component => component.Markdown, Table)
            .Add(component => component.ExpandTableLabel, "放大表格"));

        Assert.Equal("放大表格", viewer.Find("button.pmd-table-expand").GetAttribute("aria-label"));
    }

    [Fact(DisplayName = "The button opens the table in a dialog over the page, which the script opens, and its closing takes it away")]
    public void Click_OpensDialog_ClosingRemovesIt()
    {
        var viewer = Show(Table, extraClass: "themed");

        viewer.Find("button.pmd-table-expand").Click();

        var dialog = viewer.Find("dialog.pmd-table-view");
        Assert.Equal("pmd pmd-table-view themed", dialog.GetAttribute("class"));
        Assert.Equal(["Name", "Link1"], dialog.QuerySelectorAll(".pmd-table-view-sheet > .pmd-table thead th").Select(cell => cell.TextContent));
        Assert.Empty(dialog.QuerySelectorAll(".pmd-table-expand, .pmd-table-frame"));
        Assert.Equal("Close", dialog.QuerySelector(".pmd-zoom-toolbar button.pmd-zoom-close")!.GetAttribute("aria-label"));
        var open = Assert.Single(_module.Invocations["openTableView"]);
        Assert.IsType<ElementReference>(open.Arguments[0]);

        viewer.InvokeAsync(() => new MarkdownViewerBridge(viewer.Instance).TableViewClosed());

        Assert.Empty(viewer.FindAll("dialog"));
        Assert.Null(viewer.Instance.ExpandedTable);
    }

    [Fact(DisplayName = "A footnote link in the table over the page closes it, then moves to the note in the text, whose back link still reaches the reference in the text")]
    public void FootnoteInDialog_ClosesThenMoves()
    {
        var viewer = Show(Table);
        var reference = viewer.Find("div.pmd sup.pmd-fnref a").GetAttribute("blazor:elementReference");
        viewer.Find("button.pmd-table-expand").Click();

        viewer.Find("dialog sup.pmd-fnref a").Click();

        Assert.Single(_module.Invocations["closeDialog"]);
        Assert.Empty(viewer.FindAll("dialog"));

        viewer.Find("a.pmd-fnback").Click();

        var back = _module.Invocations["scrollToAnchor"][^1];
        Assert.Equal(reference, ((ElementReference)back.Arguments[0]!).Id);
    }
}

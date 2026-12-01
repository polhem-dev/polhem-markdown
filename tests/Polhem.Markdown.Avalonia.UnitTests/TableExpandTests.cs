using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using static Polhem.Markdown.Avalonia.UnitTests.ViewerHost;

namespace Polhem.Markdown.Avalonia.UnitTests;

/// <summary>A table too wide for the viewer opened over the window (polhem-dev/polhem-markdown#157).</summary>
[Collection(HeadlessCollection.Name)]
public class TableExpandTests(HeadlessSession session)
{
    private const string Wide = """
        | Repository | Stars | Forks | Watchers | Open issues | Views | Clones | Referrers |
        |---|---|---|---|---|---|---|---|
        | polhem-markdown-something-long | 20 | 2 | 0 | 0 | 36 / 17 | 96 / 30 | [example.org](https://example.org/a) and more text |
        """;

    private const string Narrow = """
        | A | B |
        |---|---|
        | 1 | 2 |
        """;

    private static void Click(Window window, Control control, Point? at = null)
    {
        var point = control.TranslatePoint(at ?? new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    private static TableView Table(MarkdownViewer viewer) => Descendants<TableView>(viewer).Single();

    [Fact(DisplayName = "A table wider than the viewer shows the expand button at its top right, and one that fits shows none")]
    public Task Button_ShowsOnlyWhenTheTableOverflows() => session.RunAsync(() =>
    {
        var (_, wide) = Show(Wide);
        var (_, narrow) = Show(Narrow);

        var table = Table(wide);
        Assert.True(table.Overflows);
        Assert.True(table.ExpandButton.IsVisible);
        Assert.Equal(table.Bounds.Width - 4, table.ExpandButton.Bounds.Right, 1);
        Assert.Equal(4, table.ExpandButton.Bounds.Top, 1);
        Assert.Equal("Expand table", ControlAutomationPeer.CreatePeerForElement(table.ExpandButton).GetName());

        Assert.False(Table(narrow).ExpandButton.IsVisible);
    });

    [Fact(DisplayName = "The button goes away when the viewer grows wide enough for the table, and comes back when it narrows")]
    public Task Button_FollowsTheWidth() => session.RunAsync(() =>
    {
        var (window, viewer) = Show(Wide);
        var table = Table(viewer);

        window.Width = 3000;
        Dispatcher.UIThread.RunJobs();
        Assert.False(table.ExpandButton.IsVisible);

        window.Width = 600;
        Dispatcher.UIThread.RunJobs();
        Assert.True(table.ExpandButton.IsVisible);
    });

    [Fact(DisplayName = "When the table is wider than what shows of it, the button sits at the right edge of the part in view and follows it")]
    public Task Button_FollowsTheVisibleRightEdge() => session.RunAsync(() =>
    {
        // The viewer is wider than the window, in a scroll viewer that scrolls sideways, and the table wider still.
        var viewer = new MarkdownViewer { ImageLoader = NoImages, Width = 1000 };
        viewer.Markdown = Wide.Replace("| Referrers |", "| Referrers | Another column with a long heading | And one more long heading here |", StringComparison.Ordinal)
            .Replace("|---|---|---|---|---|---|---|---|", "|---|---|---|---|---|---|---|---|---|---|", StringComparison.Ordinal)
            .Replace("and more text |", "and more text | x | y |", StringComparison.Ordinal);
        var outer = new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, Content = viewer };
        var window = new Window { Width = 600, Height = 800, Content = outer };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var table = Table(viewer);
        Assert.True(table.ExpandButton.IsVisible);

        double ButtonRightInWindow() => table.ExpandButton.TranslatePoint(new Point(table.ExpandButton.Bounds.Width, 0), window)!.Value.X;

        Assert.Equal(outer.Viewport.Width - 4, ButtonRightInWindow(), 1);

        outer.Offset = new Vector(200, 0);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(outer.Viewport.Width - 4, ButtonRightInWindow(), 1);

        outer.Offset = new Vector(outer.Extent.Width, 0);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(table.Bounds.Width - 4, table.ExpandButton.Bounds.Right, 1);
    });

    [Fact(DisplayName = "With ExpandTables off, a wide table shows no button")]
    public Task ExpandTablesOff_HidesTheButton() => session.RunAsync(() =>
    {
        var (_, viewer) = Show(Wide);

        viewer.ExpandTables = false;
        Dispatcher.UIThread.RunJobs();
        Assert.False(Table(viewer).ExpandButton.IsVisible);

        viewer.ExpandTables = true;
        Dispatcher.UIThread.RunJobs();
        Assert.True(Table(viewer).ExpandButton.IsVisible);
    });

    [Fact(DisplayName = "The button opens the whole table over the window, and Escape closes it and gives the button back the focus")]
    public Task Button_OpensOverlay_EscapeCloses() => session.RunAsync(() =>
    {
        var (window, viewer) = Show(Wide);
        var table = Table(viewer);

        Click(window, table.ExpandButton);

        var overlay = Assert.IsType<TableExpandOverlay>(viewer.TableExpand);
        Assert.Contains(overlay, OverlayLayer.GetOverlayLayer(window)!.Children);
        Assert.Equal(window.ClientSize, overlay.Bounds.Size);
        Assert.True(overlay.IsFocused);
        var grid = Assert.IsType<Grid>(overlay.Scroller.Content);
        Assert.Equal(8, grid.ColumnDefinitions.Count);
        Assert.Contains(grid.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "Referrers" || text.Inlines?.Text == "Referrers");

        window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);

        Assert.Null(viewer.TableExpand);
        Assert.DoesNotContain(overlay, OverlayLayer.GetOverlayLayer(window)!.Children);
        Assert.True(table.ExpandButton.IsFocused);
    });

    [Fact(DisplayName = "The close button and a click on the backdrop close the table, and a click on the table does not")]
    public Task CloseButtonAndBackdrop_Close() => session.RunAsync(() =>
    {
        var (window, viewer) = Show(Wide);
        var table = Table(viewer);

        Click(window, table.ExpandButton);
        Click(window, viewer.TableExpand!.CloseButton);
        Assert.Null(viewer.TableExpand);

        Click(window, table.ExpandButton);
        var overlay = viewer.TableExpand!;
        Click(window, overlay.Scroller);
        Assert.Same(overlay, viewer.TableExpand);

        Click(window, overlay, new Point(4, overlay.Bounds.Height - 4));
        Assert.Null(viewer.TableExpand);
    });

    [Fact(DisplayName = "A link in the table open over the window raises LinkActivated on the viewer")]
    public Task LinkInOverlay_ReachesTheViewer() => session.RunAsync(() =>
    {
        var (window, viewer) = Show(Wide);
        var activated = new List<Uri>();
        viewer.LinkActivated += (_, e) =>
        {
            activated.Add(e.Uri);
            e.Handled = true;
        };

        Click(window, Table(viewer).ExpandButton);
        var link = viewer.TableExpand!.GetVisualDescendants().OfType<MarkdownTextBlock>().Single(text => text.ToString().StartsWith("example.org", StringComparison.Ordinal));
        link.ActivateLink(0);

        Assert.Equal([new Uri("https://example.org/a")], activated);
    });
}

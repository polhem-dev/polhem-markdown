using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Polhem.Markdown.Model;

namespace Polhem.Markdown.Avalonia;

/// <summary>
/// A table: its grid in a scroll viewer that scrolls sideways when the table is wider than the text, and, while it is and
/// <see cref="MarkdownViewer.ExpandTables"/> is on, a button floating over the top right corner of the part of the table
/// in view that opens the whole table over the window (polhem-dev/polhem-markdown#157).
/// </summary>
internal sealed class TableView : Panel
{
    private const double ButtonSize = 28;
    private const double Gap = 4;

    private readonly MarkdownViewer _viewer;
    private Rect _viewport;

    public TableView(MarkdownViewer viewer, TableNode table, Control grid)
    {
        _viewer = viewer;
        Table = table;
        Scroller = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = grid,
        };
        Scroller.PropertyChanged += (_, e) =>
        {
            if (e.Property == ScrollViewer.ExtentProperty || e.Property == ScrollViewer.ViewportProperty)
            {
                UpdateExpandButton();
            }
        };
        Children.Add(Scroller);

        ExpandButton = OverlayChrome.FloatingButton(OverlayChrome.ExpandIconPath, viewer.ExpandTableLabel, ButtonSize);
        ExpandButton.HorizontalAlignment = HorizontalAlignment.Right;
        ExpandButton.VerticalAlignment = VerticalAlignment.Top;
        ExpandButton.Margin = new Thickness(Gap);
        ExpandButton.IsVisible = false;
        ExpandButton.Click += (_, _) => _viewer.ExpandTable(this);
        Children.Add(ExpandButton);

        // NOTE: the table can be wider than what shows of it, as when the viewer is in a scroll viewer that scrolls
        // sideways or is cut off by the window, so the button follows the right edge of the part in view.
        EffectiveViewportChanged += (_, e) =>
        {
            _viewport = e.EffectiveViewport;
            PlaceExpandButton();
        };
        PropertyChanged += (_, e) =>
        {
            if (e.Property == BoundsProperty)
            {
                PlaceExpandButton();
            }
        };
    }

    /// <summary>The table shown, which the viewer builds again in the larger view.</summary>
    public TableNode Table { get; }

    public ScrollViewer Scroller { get; }

    public Button ExpandButton { get; }

    /// <summary>Whether the table is wider than the room it has, so that it scrolls sideways.</summary>
    public bool Overflows => Scroller.Extent.Width > Scroller.Viewport.Width + 0.5;

    /// <summary>Shows the button while the table does not fit and the viewer lets tables open larger.</summary>
    public void UpdateExpandButton() => ExpandButton.IsVisible = _viewer.ExpandTables && Overflows;

    /// <summary>
    /// Moves the button in from the table's right edge by as much of the table as is out of view on the right, keeping it
    /// over the table.
    /// </summary>
    private void PlaceExpandButton()
    {
        var width = Bounds.Width;
        var hidden = _viewport.Width > 0 ? Math.Max(0, width - _viewport.Right) : 0;
        hidden = Math.Min(hidden, Math.Max(0, width - ButtonSize - 2 * Gap));
        var margin = new Thickness(Gap, Gap, Gap + hidden, Gap);
        if (ExpandButton.Margin != margin)
        {
            ExpandButton.Margin = margin;
        }
    }
}

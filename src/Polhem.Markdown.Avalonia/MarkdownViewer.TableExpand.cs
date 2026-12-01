using Avalonia;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;

namespace Polhem.Markdown.Avalonia;

// A table too wide for the text opens over the window (polhem-dev/polhem-markdown#157).
public partial class MarkdownViewer
{
    /// <summary>Defines the <see cref="ExpandTables"/> property.</summary>
    public static readonly StyledProperty<bool> ExpandTablesProperty =
        AvaloniaProperty.Register<MarkdownViewer, bool>(nameof(ExpandTables), true);

    /// <summary>Defines the <see cref="ExpandTableLabel"/> property.</summary>
    public static readonly StyledProperty<string> ExpandTableLabelProperty =
        AvaloniaProperty.Register<MarkdownViewer, string>(nameof(ExpandTableLabel), "Expand table");

    /// <summary>
    /// Gets or sets whether a table wider than the viewer, which scrolls sideways, shows a button at the top right
    /// corner of the part of it in view that opens the whole table over the window. On by default; a table that fits
    /// shows no button.
    /// </summary>
    public bool ExpandTables
    {
        get => GetValue(ExpandTablesProperty);
        set => SetValue(ExpandTablesProperty, value);
    }

    /// <summary>
    /// Gets or sets the accessible name and tooltip of the button that opens a table over the window. Set it to translate
    /// the label.
    /// </summary>
    public string ExpandTableLabel
    {
        get => GetValue(ExpandTableLabelProperty);
        set => SetValue(ExpandTableLabelProperty, value);
    }

    /// <summary>The table open over the window, for tests.</summary>
    internal TableExpandOverlay? TableExpand { get; private set; }

    /// <summary>The table in the text whose larger view is open.</summary>
    private TableView? _expandedTable;

    /// <summary>Opens <paramref name="table"/> over the window, built again from its node.</summary>
    internal void ExpandTable(TableView table)
    {
        if (TableExpand is not null || OverlayLayer.GetOverlayLayer(this) is not { } layer)
        {
            return;
        }

        var overlay = new TableExpandOverlay(this, new MarkdownRenderer(this).TableGrid(table.Table));
        overlay.Closed += (_, _) =>
        {
            layer.Children.Remove(overlay);
            TableExpand = null;
            _expandedTable = null;
            if (table.ExpandButton.IsEffectivelyVisible)
            {
                table.ExpandButton.Focus(NavigationMethod.Unspecified);
            }
        };
        TableExpand = overlay;
        _expandedTable = table;
        layer.Children.Add(overlay);
        overlay.Focus(NavigationMethod.Unspecified);
    }

    /// <summary>Closes the table open over the window, if any, as following a link to a heading does.</summary>
    internal void CloseTableExpand() => TableExpand?.Close();

    /// <summary>
    /// The control a routed event from <paramref name="source"/> is raised from: <paramref name="source"/> itself, or, for
    /// a control in the table open over the window, the table in the text, since the overlay layer is outside the viewer
    /// and an event from it would never reach a handler on the viewer.
    /// </summary>
    internal global::Avalonia.Controls.Control EventSource(global::Avalonia.Controls.Control source) =>
        _expandedTable is { } table && TableExpand is { } overlay && overlay.IsVisualAncestorOf(source) ? table : source;

    private void OnTableExpandPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        if (change.Property == ExpandTablesProperty)
        {
            foreach (var table in _panel.GetLogicalDescendants().OfType<TableView>())
            {
                table.UpdateExpandButton();
            }
            if (!ExpandTables)
            {
                CloseTableExpand();
            }
        }
    }
}

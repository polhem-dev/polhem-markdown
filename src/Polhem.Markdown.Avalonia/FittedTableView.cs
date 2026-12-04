using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace Polhem.Markdown.Avalonia;

/// <summary>
/// A table laid out for paper (<see cref="MarkdownViewer.IsPrintLayout"/>): a table that fits the text keeps each
/// column as wide as its widest cell, and a wider one has its columns narrowed so that it fits, its cells' text wrapping,
/// as a browser lays out a table that is too wide for the page.
/// </summary>
internal sealed class FittedTableView : Decorator
{
    public FittedTableView(Grid grid)
    {
        Child = grid;
        HorizontalAlignment = HorizontalAlignment.Left;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (Child is Grid grid && double.IsFinite(availableSize.Width))
        {
            Fit(grid, availableSize.Width);
        }
        return base.MeasureOverride(availableSize);
    }

    /// <summary>Sets each column to its width for <paramref name="width"/>: its own when the table fits, else a share.</summary>
    private static void Fit(Grid grid, double width)
    {
        var natural = new double[grid.ColumnDefinitions.Count];
        foreach (var cell in grid.Children)
        {
            // NOTE: each cell is measured on its own at its unwrapped width; the grid measures it again below in the
            // column it is given.
            cell.Measure(Size.Infinity);
            var column = Math.Clamp(Grid.GetColumn(cell), 0, natural.Length - 1);
            natural[column] = Math.Max(natural[column], cell.DesiredSize.Width);
        }
        var widths = ColumnWidths(natural, width);
        for (var column = 0; column < natural.Length; column++)
        {
            var length = widths is null ? GridLength.Auto : new GridLength(widths[column]);
            if (grid.ColumnDefinitions[column].Width != length)
            {
                grid.ColumnDefinitions[column].Width = length;
            }
        }
        grid.InvalidateMeasure();
    }

    /// <summary>
    /// The width of each column for a table <paramref name="width"/> wide, or <see langword="null"/> when the columns
    /// fit at their <paramref name="natural"/> widths. A column narrower than an equal share of the room keeps its own
    /// width; the others share what is left in proportion to their own widths.
    /// </summary>
    internal static double[]? ColumnWidths(IReadOnlyList<double> natural, double width)
    {
        if (natural.Sum() <= width + 0.5)
        {
            return null;
        }
        var widths = new double[natural.Count];
        var open = Enumerable.Range(0, natural.Count).ToList();
        var remaining = width;
        while (open.Count > 0)
        {
            var share = remaining / open.Count;
            var narrow = open.Where(column => natural[column] <= share).ToList();
            if (narrow.Count == 0)
            {
                break;
            }
            foreach (var column in narrow)
            {
                widths[column] = natural[column];
                remaining -= natural[column];
                open.Remove(column);
            }
        }
        var total = open.Sum(column => natural[column]);
        foreach (var column in open)
        {
            widths[column] = Math.Max(0, remaining) * natural[column] / total;
        }
        return widths;
    }
}

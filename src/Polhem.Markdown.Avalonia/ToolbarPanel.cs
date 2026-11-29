using Avalonia;
using Avalonia.Controls;

namespace Polhem.Markdown.Avalonia;

/// <summary>
/// Lays out the editor's toolbar on one row. The children that do not fit are left out, in order from the end, and
/// <see cref="OverflowButton"/> shows at the end of the row instead, for a menu of them.
/// </summary>
/// <remarks>
/// A child left out is arranged with no size and is no tab stop, nor is the button while every child fits. A separator left
/// last in the row before the button is left out too.
/// </remarks>
internal sealed class ToolbarPanel : Panel
{
    /// <summary>Gets or sets the button that shows when children are left out. It is one of the children, the last.</summary>
    public Control? OverflowButton { get; set; }

    /// <summary>Gets the index of the first child left out at the last layout, or the number of children before the button when all fit.</summary>
    public int FirstOverflowIndex { get; private set; }

    /// <summary>The children before the overflow button.</summary>
    private IEnumerable<Control> Items => Children.Where(child => child != OverflowButton);

    /// <summary>Whether <paramref name="child"/> was left out at the last layout.</summary>
    public bool IsOverflowed(Control child) => child != OverflowButton && Children.IndexOf(child) >= FirstOverflowIndex;

    /// <inheritdoc/>
    protected override Size MeasureOverride(Size availableSize)
    {
        var infinite = new Size(double.PositiveInfinity, availableSize.Height);
        var items = Items.ToList();
        var height = 0.0;
        var total = 0.0;
        foreach (var child in items)
        {
            child.Measure(infinite);
            total += child.DesiredSize.Width;
            height = Math.Max(height, child.DesiredSize.Height);
        }
        OverflowButton?.Measure(infinite);
        var buttonWidth = OverflowButton?.DesiredSize.Width ?? 0;

        if (total <= availableSize.Width || OverflowButton is null)
        {
            FirstOverflowIndex = items.Count;
            return new Size(total, height);
        }

        var used = 0.0;
        var fit = 0;
        while (fit < items.Count && used + items[fit].DesiredSize.Width + buttonWidth <= availableSize.Width)
        {
            used += items[fit].DesiredSize.Width;
            fit++;
        }
        while (fit > 0 && items[fit - 1] is not Button)
        {
            used -= items[fit - 1].DesiredSize.Width;
            fit--;
        }
        FirstOverflowIndex = fit;
        height = Math.Max(height, OverflowButton.DesiredSize.Height);
        return new Size(used + buttonWidth, height);
    }

    /// <inheritdoc/>
    protected override Size ArrangeOverride(Size finalSize)
    {
        var x = 0.0;
        var index = 0;
        foreach (var child in Items)
        {
            var shown = index++ < FirstOverflowIndex;
            child.IsTabStop = shown;
            if (shown)
            {
                child.Arrange(new Rect(x, 0, child.DesiredSize.Width, finalSize.Height));
                x += child.DesiredSize.Width;
            }
            else
            {
                child.Arrange(default);
            }
        }
        if (OverflowButton is { } button)
        {
            var overflowing = FirstOverflowIndex < index;
            button.IsTabStop = overflowing;
            button.Arrange(overflowing ? new Rect(x, 0, button.DesiredSize.Width, finalSize.Height) : default);
        }
        return finalSize;
    }
}

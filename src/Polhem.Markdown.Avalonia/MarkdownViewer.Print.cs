using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using Polhem.Markdown.Avalonia.Images;

namespace Polhem.Markdown.Avalonia;

// What a PDF needs from the viewer laid out for paper (polhem-dev/polhem-markdown#183). These members stay internal, for
// MarkdownPdf in this assembly (polhem-dev/polhem-markdown#188); public ones are worth adding only for another use.
public partial class MarkdownViewer
{
    /// <summary>
    /// Whether the viewer is laid out for paper: code blocks show no buttons and wrap, tables are narrowed to the width
    /// and wrap, wide formulas are scaled down, and single emoji are drawn as emoji sequences are, all with nothing that
    /// scrolls. Set it before <see cref="Markdown"/>.
    /// </summary>
    internal bool IsPrintLayout { get; init; }

    /// <summary>
    /// Completes once every image the text asked for has loaded and is shown, has failed or has been held back, and the
    /// viewer has been laid out with them.
    /// </summary>
    /// <remarks>
    /// The viewer must be in a visual tree, since an image starts to show once it is. A redirect held back while an image
    /// was loading, or a held-back image loaded again, adds its own load, which is waited for too.
    /// </remarks>
    internal async Task WhenImagesSettledAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            UpdateLayout();
            var pending = _images.Values.Cast<Task>()
                .Concat(_panel.GetLogicalDescendants().OfType<ImageView>().Select(image => image.Shown))
                .Where(task => !task.IsCompleted)
                .ToList();
            if (pending.Count == 0)
            {
                // NOTE: a view shows its image in a continuation on the UI thread, and a redirect held back is posted
                // there too, so the queue runs once more before the images are taken as settled.
                await global::Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() => { }, global::Avalonia.Threading.DispatcherPriority.Background, cancellationToken);
                UpdateLayout();
                if (_images.Values.All(task => task.IsCompleted)
                    && _panel.GetLogicalDescendants().OfType<ImageView>().All(image => image.Shown.IsCompleted))
                {
                    return;
                }
                continue;
            }
            // A load that fails leaves the image's alternative text, which is settled too.
            await Task.WhenAll(pending).WaitAsync(cancellationToken)
                .ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);
            cancellationToken.ThrowIfCancellationRequested();
        }
    }

    /// <summary>
    /// The vertical extents a page must not end inside, in the viewer's coordinates: each line of a text, each row of a
    /// table, and each control drawn whole, such as an image, a formula or a diagram.
    /// </summary>
    internal List<(double Top, double Bottom)> PageBreakSpans()
    {
        var spans = new List<(double Top, double Bottom)>();
        AddSpans(_panel, spans);
        return spans;
    }

    private void AddSpans(Visual parent, List<(double Top, double Bottom)> spans)
    {
        foreach (var child in parent.GetVisualChildren().Where(c => c.IsVisible && c.Bounds.Height > 0 && c is not ScrollBar))
        {
            switch (child)
            {
                case TextBlock text:
                    AddLines(text, spans);
                    break;
                case Grid grid when grid.GetValue(TextGroupProperty) == TextGroup.Table:
                    AddRows(grid, spans);
                    break;
                default:
                    if (child.GetVisualChildren().Any())
                    {
                        AddSpans(child, spans);
                    }
                    else if (Extent(child, 0, child.Bounds.Height) is { } extent)
                    {
                        spans.Add(extent);
                    }
                    break;
            }
        }
    }

    private void AddLines(TextBlock text, List<(double Top, double Bottom)> spans)
    {
        var y = text.Padding.Top;
        foreach (var height in text.TextLayout.TextLines.Select(line => line.Height))
        {
            if (Extent(text, y, height) is { } extent)
            {
                spans.Add(extent);
            }
            y += height;
        }
    }

    /// <summary>
    /// Where a band of <paramref name="visual"/>, from <paramref name="top"/> down by <paramref name="height"/> in its
    /// own coordinates, is in the viewer's, through any scaling between them, such as a diagram's or a formula's.
    /// </summary>
    private (double Top, double Bottom)? Extent(Visual visual, double top, double height)
    {
        if (visual.TransformToVisual(this) is not { } transform)
        {
            return null;
        }
        var bounds = new Rect(0, top, Math.Max(visual.Bounds.Width, 1), height).TransformToAABB(transform);
        return (bounds.Top, bounds.Bottom);
    }

    /// <summary>Adds each row of a table whole, from the top of its highest cell to the bottom of its lowest.</summary>
    private void AddRows(Grid grid, List<(double Top, double Bottom)> spans)
    {
        foreach (var row in grid.Children.GroupBy(Grid.GetRow))
        {
            var extents = row
                .Select(cell => Extent(cell, 0, cell.Bounds.Height))
                .OfType<(double Top, double Bottom)>()
                .ToList();
            if (extents.Count > 0)
            {
                spans.Add((extents.Min(extent => extent.Top), extents.Max(extent => extent.Bottom)));
            }
        }
    }

    /// <summary>
    /// Each link shown, with the rectangles it covers in the viewer's coordinates, one for each line it is on, and its
    /// target: an address, or the anchor id of a link within the text. A link in a collapsed section is left out.
    /// </summary>
    internal List<(IReadOnlyList<Rect> Rectangles, Uri? Target, string? AnchorId)> LinkLayouts()
    {
        var links = new List<(IReadOnlyList<Rect> Rectangles, Uri? Target, string? AnchorId)>();
        foreach (var text in _panel.GetVisualDescendants().OfType<MarkdownTextBlock>().Where(text => text.IsEffectivelyVisible))
        {
            if (text.TranslatePoint(default, this) is not { } origin)
            {
                continue;
            }
            for (var index = 0; index < text.Links.Count; index++)
            {
                var link = text.Links[index];
                var rectangles = text.LinkRectangles(index)
                    .Where(rectangle => rectangle.Width > 0 && rectangle.Height > 0)
                    .Select(rectangle => rectangle.Translate(origin))
                    .ToList();
                if (rectangles.Count > 0)
                {
                    links.Add((rectangles, link.Target, link.AnchorId));
                }
            }
        }
        return links;
    }

    /// <summary>
    /// The top of the control a link within the text moves to, in the viewer's coordinates, or <see langword="null"/>
    /// when the viewer shows no such control.
    /// </summary>
    internal double? AnchorTop(string anchorId)
    {
        var target = _panel.GetLogicalDescendants()
            .OfType<Control>()
            .FirstOrDefault(control => control.GetValue(AnchorIdsProperty).Contains(anchorId, StringComparer.Ordinal));
        return target is { IsEffectivelyVisible: true } && target.TranslatePoint(default, this) is { } point ? point.Y : null;
    }
}

using Avalonia;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Avalonia.Skia.Helpers;
using SkiaSharp;

namespace Polhem.Markdown.Avalonia.Pdf;

/// <summary>
/// Draws a <see cref="MarkdownViewer"/> laid out for paper into the pages of a PDF: the viewer is one column of the
/// text's width, and each page is a slice of it, ending where <see cref="PageBreaks"/> chooses.
/// </summary>
internal static class PdfPageWriter
{
    private static readonly Vector s_dpi = new(96, 96);

    /// <summary>The prefix of the named destinations a link within the text goes to, which keeps them apart from others.</summary>
    private const string DestinationPrefix = "pmd-";

    /// <summary>The PDF of <paramref name="viewer"/>, laid out at <see cref="PdfLayout.ColumnWidth"/> with its images shown.</summary>
    public static async Task<byte[]> WriteAsync(MarkdownViewer viewer, PdfLayout layout, string? title, string? author, CancellationToken cancellationToken)
    {
        viewer.UpdateLayout();
        var height = viewer.Bounds.Height;
        var headings = viewer.Headings
            .Select(heading => viewer.GetVerticalOffset(heading.SourceOffset))
            .OfType<double>()
            .ToList();
        var keepAfterHeading = viewer.GetValue(TextElement.FontSizeProperty) * 4;
        var tops = PageBreaks.Choose(height, layout.PageColumnHeight, viewer.PageBreakSpans(), headings, keepAfterHeading);
        var links = viewer.LinkLayouts();
        var destinations = Destinations(viewer, links, tops);

        using var stream = new MemoryStream();
        // NOTE: the metadata starts from Skia's defaults. A new value leaves its other fields at zero, with which Skia
        // draws nothing on the pages.
        var metadata = SKDocumentPdfMetadata.Default;
        metadata.Title = title ?? string.Empty;
        metadata.Author = author ?? string.Empty;
        using (var document = SKDocument.CreatePdf(stream, metadata))
        {
            var transform = viewer.RenderTransform;
            var origin = viewer.RenderTransformOrigin;
            viewer.RenderTransformOrigin = RelativePoint.TopLeft;
            try
            {
                for (var page = 0; page < tops.Count; page++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var top = tops[page];
                    var bottom = page + 1 < tops.Count ? tops[page + 1] : height;
                    var canvas = document.BeginPage((float)layout.PageWidth, (float)layout.PageHeight);
                    canvas.Save();
                    canvas.ClipRect(SKRect.Create(
                        (float)layout.Margin.Left, (float)layout.Margin.Top, (float)layout.TextWidth, (float)((bottom - top) * PdfLayout.Scale)));
                    // NOTE: Avalonia replaces the canvas's matrix with its own, so the page's offset, scale and margin
                    // reach the drawing as the viewer's render transform.
                    viewer.RenderTransform = new MatrixTransform(
                        Matrix.CreateTranslation(0, -top)
                        * Matrix.CreateScale(PdfLayout.Scale, PdfLayout.Scale)
                        * Matrix.CreateTranslation(layout.Margin.Left, layout.Margin.Top));
                    await DrawingContextHelper.RenderAsync(canvas, viewer, new Rect(0, 0, layout.PageWidth, layout.PageHeight), s_dpi);
                    canvas.Restore();
                    canvas.ResetMatrix();
                    AddLinks(canvas, layout, links, destinations, top, bottom);
                    foreach (var (name, (destinationPage, y)) in destinations)
                    {
                        if (destinationPage == page)
                        {
                            canvas.DrawNamedDestinationAnnotation(ToPage(layout, 0, y - top), name);
                        }
                    }
                    document.EndPage();
                }
            }
            finally
            {
                viewer.RenderTransform = transform;
                viewer.RenderTransformOrigin = origin;
            }
            document.Close();
        }
        return PdfTextLayer.RepairRadicals(stream.ToArray());
    }

    /// <summary>
    /// The page and the position on the column of each anchor a link within the text goes to, by the name of its
    /// destination in the PDF.
    /// </summary>
    private static Dictionary<string, (int Page, double Y)> Destinations(
        MarkdownViewer viewer, List<(IReadOnlyList<Rect> Rectangles, Uri? Target, string? AnchorId)> links, IReadOnlyList<double> tops)
    {
        var destinations = new Dictionary<string, (int Page, double Y)>(StringComparer.Ordinal);
        foreach (var anchorId in links.Select(link => link.AnchorId).OfType<string>().Distinct(StringComparer.Ordinal))
        {
            if (viewer.AnchorTop(anchorId) is { } y)
            {
                var page = 0;
                while (page + 1 < tops.Count && tops[page + 1] <= y)
                {
                    page++;
                }
                destinations[DestinationPrefix + anchorId] = (page, y);
            }
        }
        return destinations;
    }

    /// <summary>
    /// Makes the part of each link on the page, from <paramref name="top"/> to <paramref name="bottom"/> of the column,
    /// clickable: an address opens, and a link within the text goes to its destination.
    /// </summary>
    private static void AddLinks(
        SKCanvas canvas,
        PdfLayout layout,
        List<(IReadOnlyList<Rect> Rectangles, Uri? Target, string? AnchorId)> links,
        Dictionary<string, (int Page, double Y)> destinations,
        double top,
        double bottom)
    {
        foreach (var (rectangles, target, anchorId) in links)
        {
            var destination = anchorId is not null && destinations.ContainsKey(DestinationPrefix + anchorId) ? DestinationPrefix + anchorId : null;
            if (destination is null && !IsWebAddress(target))
            {
                continue;
            }
            foreach (var rectangle in rectangles)
            {
                var visible = rectangle.Intersect(new Rect(rectangle.X, top, rectangle.Width, bottom - top));
                if (visible.Height <= 0 || visible.Width <= 0)
                {
                    continue;
                }
                var position = ToPage(layout, visible.X, visible.Y - top);
                var area = SKRect.Create(position.X, position.Y, (float)(visible.Width * PdfLayout.Scale), (float)(visible.Height * PdfLayout.Scale));
                if (destination is not null)
                {
                    canvas.DrawLinkDestinationAnnotation(area, destination);
                }
                else
                {
                    canvas.DrawUrlAnnotation(area, target!.AbsoluteUri);
                }
            }
        }
    }

    /// <summary>
    /// Whether a link goes to an address a PDF reader can open anywhere. A <c>file</c> address names a folder of the
    /// computer the PDF was made on, and leads nowhere once the PDF is opened elsewhere.
    /// </summary>
    private static bool IsWebAddress(Uri? target) =>
        target is { IsAbsoluteUri: true } && (target.Scheme == Uri.UriSchemeHttp || target.Scheme == Uri.UriSchemeHttps || target.Scheme == Uri.UriSchemeMailto);

    /// <summary>A position on the column, relative to the page's top, as a point on the page.</summary>
    private static SKPoint ToPage(PdfLayout layout, double x, double y) =>
        new((float)(layout.Margin.Left + x * PdfLayout.Scale), (float)(layout.Margin.Top + y * PdfLayout.Scale));
}

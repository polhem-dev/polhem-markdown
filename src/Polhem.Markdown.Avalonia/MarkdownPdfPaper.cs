namespace Polhem.Markdown.Avalonia;

/// <summary>The size of the pages <see cref="MarkdownPdf"/> writes, in points (1/72 inch), portrait.</summary>
public sealed class MarkdownPdfPaper
{
    /// <summary>Initializes a new instance of the <see cref="MarkdownPdfPaper"/> class.</summary>
    /// <param name="width">The width of a page, in points.</param>
    /// <param name="height">The height of a page, in points.</param>
    /// <exception cref="ArgumentOutOfRangeException">A size is zero, negative or not finite.</exception>
    public MarkdownPdfPaper(double width, double height)
    {
        if (!double.IsFinite(width) || width <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width), width, "The width must be a positive number of points.");
        }
        if (!double.IsFinite(height) || height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(height), height, "The height must be a positive number of points.");
        }
        Width = width;
        Height = height;
    }

    /// <summary>Gets ISO A4 paper, 210 by 297 mm.</summary>
    public static MarkdownPdfPaper A4 { get; } = new(595.28, 841.89);

    /// <summary>Gets US Letter paper, 8.5 by 11 inches.</summary>
    public static MarkdownPdfPaper Letter { get; } = new(612, 792);

    /// <summary>Gets the width of a page, in points.</summary>
    public double Width { get; }

    /// <summary>Gets the height of a page, in points.</summary>
    public double Height { get; }
}

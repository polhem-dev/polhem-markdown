using Avalonia;

namespace Polhem.Markdown.Avalonia.Pdf;

/// <summary>A page's size and its text area, in points, and the size of the viewer's column that fills the text area.</summary>
internal sealed record PdfLayout(double PageWidth, double PageHeight, Thickness Margin)
{
    /// <summary>
    /// How large one of the viewer's units is printed, in points: 96 units to the inch on screen are 72 points to the
    /// inch on paper, as a browser prints a page.
    /// </summary>
    public const double Scale = 0.75;

    public double TextWidth => PageWidth - Margin.Left - Margin.Right;

    public double TextHeight => PageHeight - Margin.Top - Margin.Bottom;

    /// <summary>The width the viewer is laid out at, in its own units.</summary>
    public double ColumnWidth => TextWidth / Scale;

    /// <summary>The height of a page's text area, in the viewer's units.</summary>
    public double PageColumnHeight => TextHeight / Scale;

    /// <exception cref="ArgumentException">The margins leave no room for text.</exception>
    public static PdfLayout For(MarkdownPdfPaper paper, Thickness margin)
    {
        ArgumentNullException.ThrowIfNull(paper);
        var layout = new PdfLayout(paper.Width, paper.Height, margin);
        var sides = new[] { margin.Left, margin.Top, margin.Right, margin.Bottom };
        if (sides.Any(side => !double.IsFinite(side) || side < 0) || layout.TextWidth < 1 || layout.TextHeight < 1)
        {
            throw new ArgumentException("The margins must be zero or more and leave room for text on the paper.", nameof(margin));
        }
        return layout;
    }
}

using Avalonia;
using Avalonia.Media;

namespace Polhem.Markdown.Avalonia;

/// <summary>How <see cref="MarkdownPdf"/> lays a Markdown text out on paper.</summary>
public sealed class MarkdownPdfOptions
{
    /// <summary>Gets or sets the paper. The default is <see cref="MarkdownPdfPaper.A4"/>.</summary>
    public MarkdownPdfPaper Paper { get; set; } = MarkdownPdfPaper.A4;

    /// <summary>
    /// Gets or sets the margins around the text on each page, in points (1/72 inch). The default is 2 cm on every side.
    /// </summary>
    public Thickness Margin { get; set; } = new(56.69);

    /// <summary>
    /// Gets or sets the title written in the PDF's properties, or <see langword="null"/>, the default, for the text of the
    /// first heading.
    /// </summary>
    public string? Title { get; set; }

    /// <summary>Gets or sets the author written in the PDF's properties, or <see langword="null"/> for none.</summary>
    public string? Author { get; set; }

    /// <summary>
    /// Gets or sets the font family of the text, or <see langword="null"/>, the default, for the application's own.
    /// </summary>
    /// <remarks>
    /// The PDF embeds the glyphs it uses from the fonts the text is drawn with; no font comes with the package.
    /// </remarks>
    public FontFamily? FontFamily { get; set; }

    /// <summary>
    /// Gets or sets the size of the text in the viewer's units, which print at 72 to the inch where the screen shows 96,
    /// as a browser prints a page; <see langword="null"/>, the default, is the application's own size.
    /// </summary>
    public double? FontSize { get; set; }

    /// <summary>
    /// Gets or sets the font family of code, or <see langword="null"/>, the default, for
    /// <see cref="MarkdownViewer.CodeFontFamily"/>'s default.
    /// </summary>
    public FontFamily? CodeFontFamily { get; set; }

    /// <summary>
    /// Gets or sets the font family of Chinese, Japanese and Korean text, as <see cref="MarkdownViewer.CjkFontFamily"/>
    /// sets it for the viewer. The default is <see langword="null"/>.
    /// </summary>
    public FontFamily? CjkFontFamily { get; set; }

    /// <summary>
    /// Gets or sets the options the text is read with, such as the link schemes that can be clicked in the PDF;
    /// <see langword="null"/>, the default, uses the defaults of <see cref="Markdown.MarkdownOptions"/>.
    /// </summary>
    public MarkdownOptions? MarkdownOptions { get; set; }

    /// <summary>
    /// Gets or sets what loads an image, as <see cref="MarkdownViewer.ImageLoader"/> does for the viewer: it returns the
    /// image's bytes, or <see langword="null"/> when the image cannot be had. <see langword="null"/>, the default, uses
    /// the viewer's own loader, which fetches <c>http</c> and <c>https</c> images and reads <c>file</c> ones.
    /// </summary>
    /// <remarks>
    /// <para>
    /// It is called only for sources <see cref="MarkdownOptions"/> allows: by default <c>https</c> images from any host,
    /// and no <c>file</c> image until <c>file</c> is added to <see cref="Markdown.MarkdownOptions.AllowedImageSchemes"/>.
    /// <see cref="MarkdownPdf.WriteAsync"/> waits until every image has loaded or failed, so a loader that may wait long
    /// should give up on its own.
    /// </para>
    /// <para>
    /// With the default, writing a PDF reads the document's images as showing it in the viewer does, so the hosts they
    /// come from see the request. A host that must not read anything passes a loader that returns
    /// <see langword="null"/>; each image then shows its alternative text. Unlike <see cref="MarkdownHtml"/>, which can
    /// keep an image it does not read as a link, a PDF has nowhere to load it from later.
    /// </para>
    /// </remarks>
    public Func<Uri, CancellationToken, Task<Stream?>>? ImageLoader { get; set; }
}

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Polhem.Markdown.Avalonia.Pdf;

namespace Polhem.Markdown.Avalonia;

/// <summary>
/// Writes a Markdown text as a PDF that looks as <see cref="MarkdownViewer"/> shows it, drawn by Skia, with text that
/// can be searched and copied.
/// </summary>
/// <remarks>
/// <para>
/// The text is laid out by a <see cref="MarkdownViewer"/> of its own, out of sight, at the width of the page's text and
/// in the light theme, then drawn page by page. On paper, code blocks and tables wrap to the width rather than scroll,
/// and the buttons the viewer shows on screen are left out. A page ends between lines, table rows and blocks, never
/// through one, unless something is taller than a page.
/// </para>
/// <para>
/// Links to <c>http</c>, <c>https</c> and <c>mailto</c> addresses can be clicked, and links within the text, such as to
/// a heading or a footnote, go to the page it is on. Characters some fonts give as Kangxi radicals in the PDF's text, such
/// as 一, 人 and 心 in PingFang, are written as the ideographs, so searching the PDF finds them.
/// </para>
/// </remarks>
public static class MarkdownPdf
{
    /// <summary>
    /// Writes <paramref name="markdown"/> to <paramref name="output"/> as a PDF.
    /// </summary>
    /// <remarks>
    /// IMPORTANT: call it on the UI thread of a running Avalonia application that shows a window or a view: the text is
    /// laid out there, out of sight, so it is styled with the application's theme. It completes once the images have
    /// loaded and the pages are written.
    /// </remarks>
    /// <param name="markdown">The Markdown text.</param>
    /// <param name="output">The stream the PDF is written to. It is left open.</param>
    /// <param name="options">The paper, fonts and images, or <see langword="null"/> for the defaults.</param>
    /// <param name="cancellationToken">Stops waiting for images and writing.</param>
    /// <exception cref="ArgumentNullException"><paramref name="markdown"/> or <paramref name="output"/> is null.</exception>
    /// <exception cref="ArgumentException">The margins leave no room for text on the paper.</exception>
    /// <exception cref="InvalidOperationException">
    /// The call is not on the UI thread, or the application shows no window or view to lay the text out in.
    /// </exception>
    public static async Task WriteAsync(string markdown, Stream output, MarkdownPdfOptions? options = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(markdown);
        ArgumentNullException.ThrowIfNull(output);
        Dispatcher.UIThread.VerifyAccess();
        options ??= new MarkdownPdfOptions();
        var layout = PdfLayout.For(options.Paper, options.Margin);
        var layer = HostLayer() ?? throw new InvalidOperationException(
            "MarkdownPdf lays the text out in the application's window or view, and the application shows none.");
        cancellationToken.ThrowIfCancellationRequested();

        var viewer = CreateViewer(options, layout);
        var paper = new ThemeVariantScope { RequestedThemeVariant = ThemeVariant.Light, Child = viewer };
        // NOTE: the viewer has to be in the window to be styled and laid out. A canvas of no size keeps it out of sight.
        var host = new Canvas { Width = 0, Height = 0, ClipToBounds = true, IsHitTestVisible = false, Children = { paper } };
        layer.Children.Add(host);
        byte[] pdf;
        try
        {
            viewer.Markdown = markdown;
            await viewer.WhenImagesSettledAsync(cancellationToken);
            var title = options.Title ?? (viewer.Headings.Count > 0 ? viewer.Headings[0].Text : null);
            pdf = await PdfPageWriter.WriteAsync(viewer, layout, title, options.Author, cancellationToken);
        }
        finally
        {
            layer.Children.Remove(host);
        }
        await output.WriteAsync(pdf, cancellationToken).ConfigureAwait(false);
    }

    private static MarkdownViewer CreateViewer(MarkdownPdfOptions options, PdfLayout layout)
    {
        var viewer = new MarkdownViewer
        {
            IsPrintLayout = true,
            Width = layout.ColumnWidth,
            Focusable = false,
            ExpandTables = false,
            ZoomImages = false,
            Options = options.MarkdownOptions,
            CjkFontFamily = options.CjkFontFamily,
        };
        if (options.CodeFontFamily is { } code)
        {
            viewer.CodeFontFamily = code;
        }
        if (options.ImageLoader is { } loader)
        {
            viewer.ImageLoader = loader;
        }
        if (options.FontFamily is { } family)
        {
            TextElement.SetFontFamily(viewer, family);
        }
        if (options.FontSize is { } size)
        {
            TextElement.SetFontSize(viewer, size);
        }
        // The text color is inherited from the window, which may be in a dark theme; paper is white.
        TextElement.SetForeground(viewer, Brushes.Black);
        return viewer;
    }

    /// <summary>
    /// The overlay layer of the window the user is working in, or of the application's view, which the text is laid out
    /// in out of sight; <see langword="null"/> when the application shows none.
    /// </summary>
    private static Canvas? HostLayer()
    {
        Visual? root = Application.Current?.ApplicationLifetime switch
        {
            IClassicDesktopStyleApplicationLifetime desktop =>
                desktop.Windows.FirstOrDefault(window => window.IsActive) ?? desktop.MainWindow ?? desktop.Windows.FirstOrDefault(),
            ISingleViewApplicationLifetime view => view.MainView,
            _ => null,
        };
        return root is null ? null : OverlayLayer.GetOverlayLayer(root);
    }
}

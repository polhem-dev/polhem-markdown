using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;

namespace Polhem.Markdown.Avalonia.UnitTests.Pdf;

/// <summary>
/// Shows a window as the application's main window, as a desktop application does, so
/// <see cref="MarkdownPdf.WriteAsync"/> finds a place to lay the text out.
/// </summary>
internal static class PdfHost
{
    public static Window Show()
    {
        var window = new Window { Width = 400, Height = 300, Content = new Border() };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop)
        {
            throw new InvalidOperationException("The test application has no desktop lifetime; see HeadlessSession.");
        }
        desktop.MainWindow = window;
        return window;
    }

    /// <summary>Writes <paramref name="markdown"/> as a PDF in a window shown for it, and returns the file.</summary>
    public static async Task<byte[]> WriteAsync(string markdown, MarkdownPdfOptions? options = null)
    {
        Show();
        using var output = new MemoryStream();
        await MarkdownPdf.WriteAsync(markdown, output, options ?? new MarkdownPdfOptions { ImageLoader = ViewerHost.NoImages });
        return output.ToArray();
    }
}

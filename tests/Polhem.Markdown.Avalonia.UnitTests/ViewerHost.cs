using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Threading;

namespace Polhem.Markdown.Avalonia.UnitTests;

internal static class ViewerHost
{
    /// <summary>
    /// Shows a viewer in a window, so it has a top level, and lays it out. Images load from <paramref name="images"/>,
    /// and by default from nowhere, so no test reaches the network.
    /// </summary>
    public static (Window Window, MarkdownViewer Viewer) Show(
        string markdown, MarkdownOptions? options = null, Func<Uri, CancellationToken, Task<Stream?>>? images = null)
    {
        var viewer = new MarkdownViewer { ImageLoader = images ?? NoImages, Options = options, Markdown = markdown };
        var window = new Window { Width = 600, Height = 800, Content = viewer };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (window, viewer);
    }

    public static Task<Stream?> NoImages(Uri source, CancellationToken cancellationToken) => Task.FromResult<Stream?>(null);

    public static IEnumerable<Control> Blocks(MarkdownViewer viewer) =>
        ((StackPanel)viewer.GetLogicalChildren().Single()).Children;

    public static IEnumerable<T> Descendants<T>(Control root) where T : Control =>
        root.GetLogicalDescendants().OfType<T>();

    /// <summary>The colour of the rendered window at <paramref name="point"/> in <paramref name="visual"/>'s coordinates.</summary>
    public static Color PixelAt(Window window, Visual visual, Point point)
    {
        var inWindow = visual.TranslatePoint(point, window)!.Value;
        using var frame = window.CaptureRenderedFrame()!;
        using var buffer = frame.Lock();
        var x = (int)inWindow.X;
        var y = (int)inWindow.Y;
        var pixel = Marshal.ReadInt32(buffer.Address, y * buffer.RowBytes + x * 4);
        var low = (byte)(pixel & 0xFF);
        var g = (byte)((pixel >> 8) & 0xFF);
        var high = (byte)((pixel >> 16) & 0xFF);
        var (r, b) = buffer.Format == PixelFormat.Rgba8888 ? (low, high) : (high, low);
        return Color.FromRgb(r, g, b);
    }
}

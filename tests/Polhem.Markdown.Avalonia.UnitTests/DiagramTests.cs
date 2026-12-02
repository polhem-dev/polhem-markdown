using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using static Polhem.Markdown.Avalonia.UnitTests.ViewerHost;

namespace Polhem.Markdown.Avalonia.UnitTests;

[Collection(HeadlessCollection.Name)]
public class DiagramTests(HeadlessSession session)
{
    // One box: a rectangle from (16, 16), 64 wide and about 42 high, with corners rounded by 8.
    private const string Box = "```mermaid\nflowchart TD\n  A[Box]\n```";

    [Fact(DisplayName = "A diagram is drawn centered at its own size and scaled down, never up, to the viewer's width")]
    public Task Render_Diagram_ScalesDownOnly() => session.RunAsync(() =>
    {
        var (_, viewer) = Show("```mermaid\nsequenceDiagram\n  Alice->>Bob: hello\n```");

        var box = Assert.IsType<Viewbox>(Assert.Single(Blocks(viewer)));
        Assert.Equal(StretchDirection.DownOnly, box.StretchDirection);
        Assert.Equal(HorizontalAlignment.Center, box.HorizontalAlignment);
        var diagram = Assert.IsType<DiagramView>(box.Child);
        Assert.True(diagram.Bounds.Width > 0 && diagram.Bounds.Height > 0);
        Assert.NotNull(diagram.Bitmap);
        Assert.Equal(diagram.Bounds.Width * 2, diagram.Bitmap.PixelSize.Width, 1.0);
    });

    [Fact(DisplayName = "A diagram the viewers cannot draw shows as code, as in the Blazor viewer")]
    public Task Render_Undrawable_ShowsCode() => session.RunAsync(() =>
    {
        var (_, viewer) = Show("```mermaid\nflowchart TD\n  A[unclosed --> B\n```");

        Assert.IsType<CodeBlockView>(Assert.Single(Blocks(viewer)));
    });

    [Theory(DisplayName = "Every diagram type is drawn with its colors resolved, so no box comes out black")]
    [MemberData(nameof(Tests.Shared.MermaidSamples.Data), MemberType = typeof(Tests.Shared.MermaidSamples))]
    public Task Render_EveryType_ResolvesColors(string type, string code) => session.RunAsync(() =>
    {
        var (_, viewer) = Show("```mermaid\n" + code + "\n```");

        var diagram = Assert.IsType<DiagramView>(Assert.IsType<Viewbox>(Assert.Single(Blocks(viewer))).Child);
        Assert.True(diagram.Bitmap is not null, type + " was not drawn");
        Assert.DoesNotContain("var(", diagram.ResolvedSvg, StringComparison.Ordinal);
        Assert.DoesNotContain("color-mix(", diagram.ResolvedSvg, StringComparison.Ordinal);
    });

    [Theory(DisplayName = "A box is drawn in a light fill on a light theme and a dark fill on a dark theme")]
    [InlineData("Light")]
    [InlineData("Dark")]
    public Task Render_Theme_SetsFill(string theme) => session.RunAsync(() =>
    {
        var (window, viewer) = Show(Box);
        window.RequestedThemeVariant = theme == "Dark" ? ThemeVariant.Dark : ThemeVariant.Light;
        viewer.SetValue(TextElement.ForegroundProperty, theme == "Dark" ? Brushes.White : Brushes.Black);
        Dispatcher.UIThread.RunJobs();
        window.CaptureRenderedFrame()?.Dispose();

        var fill = Pixel(Diagram(viewer), 24, 24);

        Assert.Equal(255, fill.A);
        Assert.True(theme == "Dark" ? Luminance(fill) < 80 : Luminance(fill) > 180, $"{theme}: {fill}");
    });

    [Fact(DisplayName = "The bitmap is drawn at the diagram's own size, so what shows on screen is the whole diagram")]
    public Task Render_Bitmap_FillsTheDiagram() => session.RunAsync(() =>
    {
        var (window, viewer) = Show(Box);
        window.Background = Brushes.White;
        var diagram = Diagram(viewer);

        // Inside the box near its top left corner, and below the box: drawn twice too large, the two would swap.
        var inBox = PixelAt(window, diagram, new Point(24, 24));
        var belowBox = PixelAt(window, diagram, new Point(48, diagram.Bounds.Height - 6));

        var fill = Pixel(diagram, 24, 24);
        Assert.True(Math.Abs(fill.R - inBox.R) + Math.Abs(fill.G - inBox.G) + Math.Abs(fill.B - inBox.B) < 10, $"{fill} {inBox}");
        Assert.NotEqual(Colors.White, inBox);
        Assert.Equal(Colors.White, belowBox);
    });

    [Fact(DisplayName = "Changing the text color draws the diagram again in it")]
    public Task Render_ForegroundChange_Redraws() => session.RunAsync(() =>
    {
        var (window, viewer) = Show(Box);
        var before = Diagram(viewer).Bitmap;

        viewer.SetValue(TextElement.ForegroundProperty, Brushes.Red);
        Dispatcher.UIThread.RunJobs();
        window.CaptureRenderedFrame()?.Dispose();

        Assert.NotSame(before, Diagram(viewer).Bitmap);
        Assert.Contains("#FF0000", Diagram(viewer).ResolvedSvg, StringComparison.Ordinal);
    });

    [Fact(DisplayName = "Find does not reach the text in a diagram, as in the Blazor viewer")]
    public Task Find_DiagramText_IsNotFound() => session.RunAsync(() =>
    {
        var (_, viewer) = Show("```mermaid\nflowchart TD\n  A[Needle]\n```");

        Assert.Equal(0, viewer.Find("Needle"));
    });

    private static DiagramView Diagram(MarkdownViewer viewer) =>
        Assert.IsType<DiagramView>(Assert.IsType<Viewbox>(Assert.Single(Blocks(viewer))).Child);

    /// <summary>The pixel of the diagram's bitmap at a point in the diagram's own units.</summary>
    private static Color Pixel(DiagramView diagram, double x, double y)
    {
        var bitmap = Assert.IsType<WriteableBitmap>(diagram.Bitmap);
        var scale = bitmap.PixelSize.Width / diagram.Bounds.Width;
        using var buffer = bitmap.Lock();
        var pixel = Marshal.ReadInt32(buffer.Address, (int)(y * scale) * buffer.RowBytes + (int)(x * scale) * 4);
        return Color.FromArgb((byte)(pixel >> 24), (byte)(pixel >> 16), (byte)(pixel >> 8), (byte)pixel);
    }

    private static double Luminance(Color color) => 0.2126 * color.R + 0.7152 * color.G + 0.0722 * color.B;
}

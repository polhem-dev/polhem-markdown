using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Polhem.Markdown.Avalonia.Diagrams;
using Polhem.Markdown.Diagrams;
using Polhem.Markdown.Model;

namespace Polhem.Markdown.Avalonia;

/// <summary>
/// Draws a diagram's SVG at the size it was laid out at, in the viewer's text and link colors on the theme's background;
/// the renderer wraps it in a <see cref="Viewbox"/> that scales it down when it is wider than the viewer.
/// </summary>
/// <remarks>
/// The SVG is drawn into a bitmap again whenever one of those colors or the theme changes, since Svg.Skia sees only
/// resolved colors (see <see cref="SvgCssResolver"/>).
/// </remarks>
internal sealed class DiagramView : Control
{
    public static readonly StyledProperty<IBrush?> TextBrushProperty =
        AvaloniaProperty.Register<DiagramView, IBrush?>(nameof(TextBrush));

    public static readonly StyledProperty<IBrush?> AccentBrushProperty =
        AvaloniaProperty.Register<DiagramView, IBrush?>(nameof(AccentBrush));

    // The page's Canvas in a browser, as the Blazor viewer has without --pmd-diagram-bg; the dark one is the
    // background of the viewer's other overlays, such as a reader's table of contents.
    private static readonly SrgbColor s_lightBackground = new(0xFF, 0xFF, 0xFF, 1);
    private static readonly SrgbColor s_darkBackground = new(0x1E, 0x1E, 0x1E, 1);

    private readonly DiagramSvg _svg;
    private WriteableBitmap? _bitmap;

    public DiagramView(MarkdownViewer viewer, DiagramNode node)
    {
        _svg = node.Svg;
        Width = _svg.Width;
        Height = _svg.Height;
        RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.HighQuality);
        Bind(TextBrushProperty, viewer.GetObservable(TextElement.ForegroundProperty));
        Bind(AccentBrushProperty, viewer.GetObservable(MarkdownViewer.LinkForegroundProperty));
    }

    public IBrush? TextBrush
    {
        get => GetValue(TextBrushProperty);
        set => SetValue(TextBrushProperty, value);
    }

    public IBrush? AccentBrush
    {
        get => GetValue(AccentBrushProperty);
        set => SetValue(AccentBrushProperty, value);
    }

    /// <summary>The SVG with the colors the view draws it in, as Svg.Skia last read it, for tests.</summary>
    internal string? ResolvedSvg { get; private set; }

    /// <summary>The bitmap the SVG was last drawn into, for tests.</summary>
    internal Bitmap? Bitmap => _bitmap;

    /// <summary>The custom properties the diagram's colors derive from, in this view's colors and theme.</summary>
    internal IReadOnlyDictionary<string, string> ThemeColors()
    {
        var dark = ActualThemeVariant is { } theme && (theme == ThemeVariant.Dark || theme.InheritVariant == ThemeVariant.Dark);
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [DiagramSvg.BackgroundProperty] = (dark ? s_darkBackground : s_lightBackground).ToCss(),
            [DiagramSvg.ForegroundProperty] = Css(TextBrush) ?? (dark ? "#E4E6EA" : "#27272A"),
            [DiagramSvg.AccentProperty] = Css(AccentBrush) ?? "#3B82F6",
        };
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == TextBrushProperty || change.Property == AccentBrushProperty || change.Property == ThemeVariantScope.ActualThemeVariantProperty)
        {
            Discard();
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Discard();
    }

    public override void Render(DrawingContext context)
    {
        if (_bitmap is null)
        {
            ResolvedSvg = SvgCssResolver.Resolve(_svg.Markup, ThemeColors());
            _bitmap = DiagramRasterizer.Rasterize(ResolvedSvg, _svg.Width, _svg.Height);
        }
        if (_bitmap is not null)
        {
            // NOTE: Skia reads the source rectangle in pixels, while `Bitmap.Size` (the default) is in device-independent
            // units, which would draw only the top-left part of a bitmap denser than 96 dpi, enlarged.
            context.DrawImage(_bitmap, new Rect(0, 0, _bitmap.PixelSize.Width, _bitmap.PixelSize.Height), new Rect(0, 0, _svg.Width, _svg.Height));
        }
    }

    /// <summary>Drops the bitmap, so the next render draws the SVG again in the current colors.</summary>
    private void Discard()
    {
        _bitmap?.Dispose();
        _bitmap = null;
        InvalidateVisual();
    }

    private static string? Css(IBrush? brush) => brush is ISolidColorBrush solid
        ? new SrgbColor(solid.Color.R, solid.Color.G, solid.Color.B, solid.Color.A / 255.0 * solid.Opacity).ToCss()
        : null;
}

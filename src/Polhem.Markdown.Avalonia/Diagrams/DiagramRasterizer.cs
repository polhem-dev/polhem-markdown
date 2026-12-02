using System.Xml;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using SkiaSharp;
using Svg;
using Svg.Model;
using Svg.Skia;

namespace Polhem.Markdown.Avalonia.Diagrams;

/// <summary>Draws a diagram's SVG, its colors already resolved, into a bitmap with Svg.Skia.</summary>
/// <remarks>
/// <para>
/// Unlike an SVG image (see <see cref="Images.SvgRasterizer"/>), a diagram does not come from a server: Mermaider wrote
/// it from the text, within its own limits on input, element count and output size, and sanitized it against an
/// allowlist. So it is not checked again here, and its limits are on the bitmap alone: a large diagram is drawn at a
/// lower density instead of at most 2048 pixels a side.
/// </para>
/// <para>
/// As for images, filters are not drawn and nothing outside the SVG is loaded.
/// </para>
/// </remarks>
internal static class DiagramRasterizer
{
    /// <summary>The density a diagram is drawn at, so it stays sharp on high-density screens.</summary>
    public const double Density = 2;

    /// <summary>The largest side of the bitmap in pixels.</summary>
    public const int MaxSide = 8192;

    /// <summary>The most pixels the bitmap has, 32 MB at four bytes a pixel.</summary>
    public const int MaxPixels = 8 * 1024 * 1024;

    /// <summary>
    /// The SVG drawn at <see cref="Density"/>, or lower for a large diagram, into a bitmap whose size in device-independent
    /// pixels is <paramref name="width"/> by <paramref name="height"/>. Returns <see langword="null"/> when Svg.Skia
    /// cannot read it.
    /// </summary>
    public static WriteableBitmap? Rasterize(string svg, double width, double height)
    {
        SvgDocument document;
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
        using (var reader = XmlReader.Create(new StringReader(svg), settings))
        {
            document = SvgDocument.Open<SvgDocument>(reader);
        }
        document.LoadOptions = new SvgDocumentLoadOptions { ExternalResources = SvgExternalResourcePolicy.Disabled };

        using var skia = new SKSvg { IgnoreAttributes = DrawAttributes.Filter };
        if (skia.FromSvgDocument(document) is not { } picture)
        {
            return null;
        }

        var scale = Math.Min(Density, Math.Min(MaxSide / Math.Max(width, height), Math.Sqrt(MaxPixels / (width * height))));
        var pixels = new PixelSize(Math.Clamp((int)Math.Ceiling(width * scale), 1, MaxSide), Math.Clamp((int)Math.Ceiling(height * scale), 1, MaxSide));
        var bitmap = new WriteableBitmap(pixels, new Vector(96 * scale, 96 * scale), PixelFormat.Bgra8888, AlphaFormat.Premul);
        using (var buffer = bitmap.Lock())
        {
            var info = new SKImageInfo(pixels.Width, pixels.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
            using var surface = SKSurface.Create(info, buffer.Address, buffer.RowBytes);
            surface.Canvas.Clear(SKColors.Transparent);
            surface.Canvas.Scale((float)(pixels.Width / width), (float)(pixels.Height / height));
            surface.Canvas.DrawPicture(picture);
        }
        return bitmap;
    }
}

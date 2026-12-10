using System.Diagnostics;
using System.Runtime.Versioning;
using Avalonia;
using Avalonia.Browser;
using Avalonia.Media;
using MarkdownGallery;
using MarkdownGallery.Browser;

[assembly: SupportedOSPlatform("browser")]

// A canvas cannot reach the system's fonts, so the browser has no font for Chinese, Japanese or Korean text. The page
// serves one next to the app, under fonts/, and the app downloads it before it starts; without it that text shows as
// boxes.
var stopwatch = Stopwatch.StartNew();
byte[]? cjkFont = null;
using (var http = new HttpClient())
{
    try
    {
        cjkFont = await http.GetByteArrayAsync(new Uri(new Uri(args[0]), "fonts/NotoSansTC.ttf"));
        Console.WriteLine($"Downloaded the CJK font, {cjkFont.Length:N0} bytes, in {stopwatch.ElapsedMilliseconds} ms.");
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"No CJK font: {ex.Message}");
    }
}

await AppBuilder.Configure<GalleryApp>()
    .WithInterFont()
    .With(new FontManagerOptions
    {
        FontFallbacks = cjkFont is null ? [] : [new FontFallback { FontFamily = new FontFamily($"{DownloadedFonts.CollectionKey}#Noto Sans TC") }],
    })
    .AfterSetup(_ =>
    {
        if (cjkFont is not null)
        {
            var fonts = new DownloadedFonts();
            // The public API reads a font from a file, so the font goes to the runtime's in-memory file system first.
            var path = Path.Combine(Path.GetTempPath(), "NotoSansTC.ttf");
            File.WriteAllBytes(path, cjkFont);
            var added = fonts.TryAddFontSource(new Uri(path));
            Console.WriteLine($"Added the CJK font: {added}, families: {string.Join(", ", fonts.Select(family => family.Name))}.");
            FontManager.Current.AddFontCollection(fonts);
        }
    })
    .StartBrowserAppAsync("out");

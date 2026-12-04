using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Polhem.Markdown.Avalonia.UnitTests.Pdf;

/// <summary>
/// Reads what the tests check from a PDF as Skia writes it, with no PDF library: its objects' dictionaries are plain
/// text, and only the content and font streams are compressed.
/// </summary>
internal sealed partial class PdfFile(byte[] bytes)
{
    private readonly string _text = Encoding.Latin1.GetString(bytes);

    public byte[] Bytes => bytes;

    /// <summary>The page objects' numbers, in page order.</summary>
    public IReadOnlyList<int> Pages =>
        [.. PageReference().Matches(Kids().Match(_text).Groups[1].Value).Select(m => Number(m.Groups[1].Value))];

    /// <summary>Each page's size, from its media box.</summary>
    public IReadOnlyList<(double Width, double Height)> PageSizes =>
        [.. Pages.Select(page => MediaBox().Match(Object(page)))
            .Select(m => (double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture)))];

    /// <summary>The addresses of the links that open one, on the page with <paramref name="index"/>.</summary>
    public IReadOnlyList<string> UriLinks(int index) =>
        [.. Annotations(index).Select(a => UriEntry().Match(a)).Where(m => m.Success).Select(m => m.Groups[1].Value)];

    /// <summary>The names of the destinations the links on the page with <paramref name="index"/> go to.</summary>
    public IReadOnlyList<string> DestinationLinks(int index) =>
        [.. Annotations(index).Select(a => DestEntry().Match(a)).Where(m => m.Success).Select(m => m.Groups[1].Value)];

    /// <summary>The index of the page each named destination is on.</summary>
    public IReadOnlyDictionary<string, int> Destinations
    {
        get
        {
            var dests = DestsReference().Match(_text);
            if (!dests.Success)
            {
                return new Dictionary<string, int>();
            }
            var pages = Pages;
            return DestinationEntry().Matches(Object(Number(dests.Groups[1].Value)))
                .ToDictionary(m => m.Groups[1].Value, m => pages.ToList().IndexOf(Number(m.Groups[2].Value)), StringComparer.Ordinal);
        }
    }

    /// <summary>How many images the file holds, color emoji drawn by Skia among them.</summary>
    public int ImageCount => ImageObject().Count(_text);

    /// <summary>The text of an entry of the document's information, such as <c>Title</c>, written as a plain string.</summary>
    public string? Info(string key) =>
        Regex.Match(_text, "/" + key + @" \(([^)]*)\)") is { Success: true } m ? m.Groups[1].Value : null;

    /// <summary>The characters the text layer maps the glyphs to, from every <c>/ToUnicode</c> table.</summary>
    public string TextLayerCharacters =>
        string.Concat(PdfTextLayerTests.Targets(PdfTextLayerTests.ToUnicodeTables(bytes))
            .Select(hex => Encoding.BigEndianUnicode.GetString(Convert.FromHexString(hex))));

    private IEnumerable<string> Annotations(int index)
    {
        var page = Object(Pages[index]);
        var annots = Annots().Match(page);
        return annots.Success
            ? ObjectReference().Matches(annots.Groups[1].Value).Select(m => Object(Number(m.Groups[1].Value)))
            : [];
    }

    private string Object(int number)
    {
        var start = _text.IndexOf($"\n{number} 0 obj", StringComparison.Ordinal);
        var end = _text.IndexOf("endobj", start, StringComparison.Ordinal);
        return _text[start..end];
    }

    private static int Number(string value) => int.Parse(value, CultureInfo.InvariantCulture);

    [GeneratedRegex(@"/Type /Pages\s*/Count \d+\s*/Kids \[([^\]]*)\]")]
    private static partial Regex Kids();

    [GeneratedRegex(@"(\d+) 0 R")]
    private static partial Regex PageReference();

    [GeneratedRegex(@"(\d+) 0 R")]
    private static partial Regex ObjectReference();

    [GeneratedRegex(@"/MediaBox \[0 0 ([\d.]+) ([\d.]+)\]")]
    private static partial Regex MediaBox();

    [GeneratedRegex(@"/Annots \[([^\]]*)\]")]
    private static partial Regex Annots();

    [GeneratedRegex(@"/URI \(([^)]*)\)")]
    private static partial Regex UriEntry();

    [GeneratedRegex(@"/Dest /([^\s>]+)")]
    private static partial Regex DestEntry();

    [GeneratedRegex(@"/Dests (\d+) 0 R")]
    private static partial Regex DestsReference();

    [GeneratedRegex(@"/(\S+) \[(\d+) 0 R /XYZ")]
    private static partial Regex DestinationEntry();

    [GeneratedRegex(@"/Subtype /Image\b")]
    private static partial Regex ImageObject();
}

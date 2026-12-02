using System.Globalization;
using System.Text.RegularExpressions;

namespace Polhem.Markdown.Avalonia.Diagrams;

/// <summary>A CSS color in sRGB: channels from 0 to 255, alpha from 0 to 1.</summary>
internal readonly partial record struct SrgbColor(double R, double G, double B, double A)
{
    /// <summary>
    /// Reads a hex color (three, four, six or eight digits), <c>rgb()</c> or <c>rgba()</c> with commas,
    /// <c>transparent</c>, <c>white</c> or <c>black</c>. Returns <see langword="null"/> for anything else.
    /// </summary>
    public static SrgbColor? Parse(string text)
    {
        text = text.Trim();
        if (text.Equals("transparent", StringComparison.OrdinalIgnoreCase))
        {
            return new SrgbColor(0, 0, 0, 0);
        }
        if (text.Equals("white", StringComparison.OrdinalIgnoreCase))
        {
            return new SrgbColor(255, 255, 255, 1);
        }
        if (text.Equals("black", StringComparison.OrdinalIgnoreCase))
        {
            return new SrgbColor(0, 0, 0, 1);
        }
        if (text.StartsWith('#'))
        {
            return Hex(text[1..]);
        }
        if (FunctionPattern().Match(text) is not { Success: true } match)
        {
            return null;
        }
        double Group(int index) => double.Parse(match.Groups[index].Value, CultureInfo.InvariantCulture);
        return new SrgbColor(Group(1), Group(2), Group(3), match.Groups[4].Success ? Group(4) : 1);
    }

    /// <summary>The color as CSS: <c>#RRGGBB</c> when opaque, <c>rgba()</c> otherwise.</summary>
    public string ToCss()
    {
        static int Byte(double channel) => (int)Math.Round(Math.Clamp(channel, 0, 255));
        var alpha = Math.Clamp(A, 0, 1);
        return alpha >= 0.999
            ? string.Create(CultureInfo.InvariantCulture, $"#{Byte(R):X2}{Byte(G):X2}{Byte(B):X2}")
            : string.Create(CultureInfo.InvariantCulture, $"rgba({Byte(R)},{Byte(G)},{Byte(B)},{alpha:0.###})");
    }

    private static SrgbColor? Hex(string digits)
    {
        if (digits.Length is 3 or 4)
        {
            digits = string.Concat(digits.Select(digit => new string(digit, 2)));
        }
        if (digits.Length is not (6 or 8) || !digits.All(char.IsAsciiHexDigit))
        {
            return null;
        }
        int Byte(int index) => int.Parse(digits.AsSpan(index, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return new SrgbColor(Byte(0), Byte(2), Byte(4), digits.Length == 8 ? Byte(6) / 255.0 : 1);
    }

    [GeneratedRegex(@"^rgba?\(\s*(\d*\.?\d+)\s*,\s*(\d*\.?\d+)\s*,\s*(\d*\.?\d+)\s*(?:,\s*(\d*\.?\d+)\s*)?\)$", RegexOptions.IgnoreCase)]
    private static partial Regex FunctionPattern();
}

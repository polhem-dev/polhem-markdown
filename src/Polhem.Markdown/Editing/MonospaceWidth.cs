using System.Globalization;
using System.Text;

namespace Polhem.Markdown.Editing;

/// <summary>How many columns of a monospaced font a text takes, for lining up the source of a table.</summary>
internal static class MonospaceWidth
{
    /// <summary>
    /// The columns <paramref name="text"/> takes: two for a wide character, none for a combining mark or a format
    /// character such as a zero-width joiner, and one for any other.
    /// </summary>
    /// <remarks>
    /// A wide character is one Unicode's East Asian Width gives as wide or full-width in the blocks listed in
    /// <see cref="IsWide"/>: Hangul, CJK ideographs, kana, Bopomofo, CJK punctuation, the full-width forms, and the
    /// emoji of the main pictograph blocks. It is the width a terminal gives them, so a table of Chinese, Japanese or
    /// Korean text lines up in a monospaced font whose wide characters are twice as wide as the others.
    /// </remarks>
    public static int Of(string text)
    {
        var width = 0;
        foreach (var rune in text.EnumerateRunes())
        {
            width += Rune.GetUnicodeCategory(rune) switch
            {
                UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark or UnicodeCategory.Format => 0,
                _ when IsWide(rune.Value) => 2,
                _ => 1,
            };
        }
        return width;
    }

    private static bool IsWide(int value) => value switch
    {
        >= 0x1100 and <= 0x115F => true,   // Hangul Jamo initial consonants
        0x2329 or 0x232A => true,          // angle brackets
        >= 0x2E80 and <= 0x303E => true,   // CJK radicals, Kangxi radicals, ideographic description, CJK punctuation
        >= 0x3041 and <= 0x33FF => true,   // kana, Bopomofo, Hangul compatibility Jamo, Kanbun, CJK compatibility
        >= 0x3400 and <= 0x4DBF => true,   // CJK unified ideographs extension A
        >= 0x4E00 and <= 0x9FFF => true,   // CJK unified ideographs
        >= 0xA000 and <= 0xA4CF => true,   // Yi
        >= 0xA960 and <= 0xA97F => true,   // Hangul Jamo extended A
        >= 0xAC00 and <= 0xD7A3 => true,   // Hangul syllables
        >= 0xF900 and <= 0xFAFF => true,   // CJK compatibility ideographs
        >= 0xFE10 and <= 0xFE19 => true,   // vertical forms
        >= 0xFE30 and <= 0xFE6F => true,   // CJK compatibility forms, small form variants
        >= 0xFF00 and <= 0xFF60 => true,   // full-width forms
        >= 0xFFE0 and <= 0xFFE6 => true,   // full-width signs
        >= 0x1F300 and <= 0x1F64F => true, // miscellaneous symbols and pictographs, emoticons
        >= 0x1F900 and <= 0x1F9FF => true, // supplemental symbols and pictographs
        >= 0x20000 and <= 0x3FFFD => true, // CJK unified ideographs extensions B and later
        _ => false,
    };
}

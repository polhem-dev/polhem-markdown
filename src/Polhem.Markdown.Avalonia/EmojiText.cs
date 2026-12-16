using System.Buffers;
using System.Globalization;
using System.Text;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace Polhem.Markdown.Avalonia;

/// <summary>
/// Finds the emoji sequences in text, so the viewer and the editor draw each one whole in <see cref="FontFamily"/>.
/// </summary>
/// <remarks>
/// NOTE: Avalonia picks a fallback font for a sequence by its first character the text's font lacks. For a keycap such as
/// <c>1</c>, U+FE0F, U+20E3 in a font that has the digit but not the keycap mark, that is U+20E3, and on macOS the first
/// font found for it may be Lucida Grande, which draws a digit inside a circle. Which font is found depends on the fonts
/// Avalonia has already loaded, so the same text could be drawn either way. Naming the emoji font for the whole sequence
/// takes it out of that search.
/// </remarks>
internal static class EmojiText
{
    /// <summary>The platforms' color emoji fonts: macOS, Windows, then Linux. Avalonia uses the first one installed.</summary>
    public static FontFamily FontFamily { get; } = new("Apple Color Emoji, Segoe UI Emoji, Noto Color Emoji");

    /// <summary>
    /// The weight emoji sequences are drawn at, whatever the weight of the text around them.
    /// </summary>
    /// <remarks>
    /// NOTE: a colour emoji font has one weight, so in bold text Avalonia would make the glyphs bold by the drawing
    /// (<see cref="FontSimulations.Bold"/>, which sets Skia's <c>SKFont.Embolden</c>). Skia's PDF backend in SkiaSharp
    /// 3.119 draws an emboldened glyph from its outline, and a colour emoji glyph has none, so the sequence was missing
    /// from a PDF (polhem-dev/polhem-markdown#184). A colour emoji has no bolder form, so this changes nothing on screen.
    /// </remarks>
    public static FontWeight FontWeight => FontWeight.Normal;

    private const int VariationSelector16 = 0xFE0F;
    private const int ZeroWidthJoiner = 0x200D;
    private const int CombiningKeycap = 0x20E3;

    /// <summary>
    /// Returns where the emoji sequences of <paramref name="text"/> are, in order: keycaps, characters followed by
    /// U+FE0F, ZWJ sequences, flags and characters with a skin tone. Each is a whole grapheme cluster. A single emoji
    /// character is left out unless <paramref name="singleEmoji"/> is set, since a text font rarely has one and the
    /// fallback finds the emoji font for it.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="singleEmoji">
    /// Whether a single character of the emoji planes is found too, for a viewer laid out for paper: the fallback draws one
    /// in bold text made bold by the drawing, which a PDF leaves out for the reason <see cref="FontWeight"/> gives.
    /// </param>
    public static IReadOnlyList<(int Start, int Length)> Find(string text, bool singleEmoji = false)
    {
        // Each sequence holds a character outside Latin-1, its selector, joiner, keycap mark or pictograph, so text all
        // in Latin-1 has none.
        if (!text.AsSpan().ContainsAnyExceptInRange('\0', '\xFF'))
        {
            return [];
        }

        var found = new List<(int Start, int Length)>();
        var index = 0;
        while (index < text.Length)
        {
            var length = StringInfo.GetNextTextElementLength(text, index);
            var cluster = text.AsSpan(index, length);
            if (IsEmojiSequence(cluster) || (singleEmoji && IsSingleEmoji(cluster)))
            {
                found.Add((index, length));
            }
            index += length;
        }
        return found;
    }

    /// <summary>
    /// Splits <paramref name="text"/> into runs for a text block of plain text, such as a heading in the table of
    /// contents: each emoji sequence in a run of its own in <see cref="FontFamily"/> at <see cref="FontWeight"/>, the text
    /// between them in runs that take the block's font.
    /// </summary>
    /// <param name="text">The text.</param>
    public static IEnumerable<Run> Runs(string text)
    {
        var start = 0;
        foreach (var (emojiStart, emojiLength) in Find(text))
        {
            if (emojiStart > start)
            {
                yield return new Run(text[start..emojiStart]);
            }
            yield return new Run(text.Substring(emojiStart, emojiLength)) { FontFamily = FontFamily, FontWeight = FontWeight };
            start = emojiStart + emojiLength;
        }
        if (start < text.Length)
        {
            yield return new Run(text[start..]);
        }
    }

    /// <summary>Whether a grapheme cluster is an emoji sequence of one of the kinds <see cref="Find"/> lists.</summary>
    internal static bool IsEmojiSequence(ReadOnlySpan<char> cluster)
    {
        if (Rune.DecodeFromUtf16(cluster, out var first, out var firstLength) != OperationStatus.Done
            || firstLength == cluster.Length)
        {
            return false;
        }

        var rest = cluster[firstLength..];
        if (IsKeycapBase(first.Value))
        {
            return rest is [(char)CombiningKeycap] or [(char)VariationSelector16, (char)CombiningKeycap];
        }
        if (IsRegionalIndicator(first.Value))
        {
            return Rune.DecodeFromUtf16(rest, out var second, out _) == OperationStatus.Done
                && IsRegionalIndicator(second.Value);
        }
        if (!IsPictographic(first.Value))
        {
            return false;
        }

        foreach (var rune in rest.EnumerateRunes())
        {
            if (rune.Value is VariationSelector16 or ZeroWidthJoiner || IsSkinTone(rune.Value) || IsTag(rune.Value))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Whether a grapheme cluster is one character of the emoji planes, U+1F000 to U+1FAFF, which a colour emoji font
    /// draws.
    /// </summary>
    internal static bool IsSingleEmoji(ReadOnlySpan<char> cluster) =>
        Rune.DecodeFromUtf16(cluster, out var rune, out var length) == OperationStatus.Done
        && length == cluster.Length && rune.Value is >= 0x1F000 and <= 0x1FAFF;

    private static bool IsKeycapBase(int value) => value is >= '0' and <= '9' or '#' or '*';

    private static bool IsRegionalIndicator(int value) => value is >= 0x1F1E6 and <= 0x1F1FF;

    private static bool IsSkinTone(int value) => value is >= 0x1F3FB and <= 0x1F3FF;

    /// <summary>The tag characters that follow a black flag in a subdivision flag, such as England's.</summary>
    private static bool IsTag(int value) => value is >= 0xE0020 and <= 0xE007F;

    /// <summary>
    /// Whether a character can start an emoji sequence: the blocks of Unicode's Extended_Pictographic property, taken by
    /// block rather than character by character.
    /// </summary>
    internal static bool IsPictographic(int value) => value switch
    {
        0x00A9 or 0x00AE or 0x203C or 0x2049 or 0x2122 or 0x2139 or 0x24C2 or 0x3030 or 0x303D or 0x3297 or 0x3299 => true,
        >= 0x2190 and <= 0x21FF => true,   // arrows
        >= 0x2300 and <= 0x23FF => true,   // miscellaneous technical: watch, hourglass, play buttons
        >= 0x25A0 and <= 0x27BF => true,   // geometric shapes, miscellaneous symbols, dingbats
        >= 0x2900 and <= 0x297F => true,   // supplemental arrows B
        >= 0x2B00 and <= 0x2BFF => true,   // miscellaneous symbols and arrows
        >= 0x1F000 and <= 0x1FAFF => true, // the emoji planes' blocks, mahjong tiles to symbols and pictographs extended A
        _ => false,
    };
}

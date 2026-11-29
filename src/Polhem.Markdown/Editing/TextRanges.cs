namespace Polhem.Markdown.Editing;

/// <summary>
/// Checks the ranges a host gives an editor, so both editors accept and refuse the same ranges and replacements.
/// </summary>
internal static class TextRanges
{
    /// <summary>Throws when <paramref name="length"/> characters from <paramref name="start"/> are not within the text.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The range is not within a text of <paramref name="textLength"/>.</exception>
    public static void Check(int start, int length, int textLength)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(start);
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(start, textLength);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(length, textLength - start);
    }

    /// <summary>
    /// Checks <paramref name="replacements"/> against a text of <paramref name="textLength"/> characters and sorts them by
    /// where they start, insertions before the range they start.
    /// </summary>
    /// <remarks>
    /// Ranges may end where the next starts, and an insertion may sit at the start or the end of a range, but two
    /// insertions at the same offset are refused, because their order would be a guess.
    /// </remarks>
    /// <exception cref="ArgumentNullException">A replacement, or its text, is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A range is not within the text.</exception>
    /// <exception cref="ArgumentException">Two ranges overlap, or two insertions are at the same offset.</exception>
    public static List<MarkdownReplacement> Order(IEnumerable<MarkdownReplacement> replacements, int textLength)
    {
        var ordered = new List<MarkdownReplacement>();
        foreach (var replacement in replacements)
        {
            // NOTE: named after the caller's parameter, the collection, rather than the element being checked.
            if (replacement?.Text is null)
            {
                throw new ArgumentNullException(nameof(replacements), "A replacement, or its text, is null.");
            }
            Check(replacement.Start, replacement.Length, textLength);
            ordered.Add(replacement);
        }
        ordered.Sort((a, b) => a.Start != b.Start ? a.Start.CompareTo(b.Start) : a.Length.CompareTo(b.Length));
        for (var i = 1; i < ordered.Count; i++)
        {
            var previous = ordered[i - 1];
            var current = ordered[i];
            if (current.Start < previous.Start + previous.Length || (current.Start == previous.Start && current.Length == 0))
            {
                throw new ArgumentException(
                    $"The replacement at {current.Start} (length {current.Length}) overlaps the one at {previous.Start} (length {previous.Length}).",
                    nameof(replacements));
            }
        }
        return ordered;
    }
}

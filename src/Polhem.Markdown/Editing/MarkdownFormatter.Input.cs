namespace Polhem.Markdown.Editing;

// The edits for what is typed over a selection: a Markdown marker wraps it.
internal static partial class MarkdownFormatter
{
    /// <summary>
    /// The characters that wrap a selection when typed over it, each closed by itself except <c>[</c> and <c>(</c>.
    /// </summary>
    /// <remarks>
    /// IMPORTANT: polhem-markdown-editor.js keeps the same characters in <c>wrapMarkers</c>, to know which keys to send;
    /// <c>MarkdownFormatterInputTests</c> checks the two agree.
    /// </remarks>
    internal const string WrapMarkers = "*_`~[(";

    /// <summary>
    /// The edit for typing <paramref name="typed"/> over the selection when it is one of <see cref="WrapMarkers"/>: the
    /// selection wrapped in it, and in its closing character, and still selected, so typing <c>*</c> twice makes it bold.
    /// <see langword="null"/> for any other text, or when nothing is selected, so the text is typed as usual.
    /// </summary>
    /// <remarks>
    /// The markers go around the selected text without the white space at its ends, as the toolbar's formats do, because
    /// emphasis cannot open before a space or close after one; a selection of white space alone is typed over as usual.
    /// </remarks>
    public static MarkdownEdit? WrapSelection(string text, int selectionStart, int selectionLength, string typed)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (typed is not [var marker] || !WrapMarkers.Contains(marker, StringComparison.Ordinal))
        {
            return null;
        }
        var start = Math.Clamp(selectionStart, 0, text.Length);
        var end = Math.Clamp(selectionStart + selectionLength, start, text.Length);
        while (start < end && char.IsWhiteSpace(text[start]))
        {
            start++;
        }
        while (end > start && char.IsWhiteSpace(text[end - 1]))
        {
            end--;
        }
        if (start == end)
        {
            return null;
        }
        var closing = marker switch
        {
            '[' => ']',
            '(' => ')',
            _ => marker,
        };
        return new MarkdownEdit(start, end - start, marker + text[start..end] + closing, start + 1, end - start);
    }
}

namespace Polhem.Markdown.Editing;

// The edits for what is typed or pasted over a selection: a Markdown marker wraps it, and an address makes it a link.
internal static partial class MarkdownFormatter
{
    /// <summary>The schemes a pasted address may use to become a link: those the viewers open by default.</summary>
    private static readonly ISet<string> s_linkSchemes = new MarkdownOptions().AllowedLinkSchemes;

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

    /// <summary>
    /// The edit for pasting <paramref name="pasted"/> over the selection when it is one absolute address: the selection
    /// becomes the text of a link to it, <c>[selection](address)</c>, with the caret after the link.
    /// <see langword="null"/> when nothing is selected, the selection spans lines, or the pasted text is anything else,
    /// so it is pasted as usual.
    /// </summary>
    /// <remarks>
    /// <para>
    /// White space around the address is ignored, but text with white space inside it is not an address. The address must
    /// name a scheme the viewers open by default (<see cref="MarkdownOptions.AllowedLinkSchemes"/>), so the editor never
    /// writes a link the viewers would refuse.
    /// </para>
    /// <para>
    /// The link goes around the selected text without the white space at its ends, as a typed marker does. An address
    /// whose parentheses do not pair up is written between angle brackets, so its closing parenthesis does not end the
    /// link early; one with angle brackets or a backslash is pasted as usual.
    /// </para>
    /// </remarks>
    public static MarkdownEdit? PasteLink(string text, int selectionStart, int selectionLength, string pasted)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(pasted);
        var start = Math.Clamp(selectionStart, 0, text.Length);
        var end = Math.Clamp(selectionStart + selectionLength, start, text.Length);
        if (start == end || text.AsSpan(start, end - start).ContainsAny('\n', '\r') || LinkAddress(pasted.Trim()) is not { } address)
        {
            return null;
        }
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
        var link = "[" + text[start..end] + "](" + address + ")";
        return new MarkdownEdit(start, end - start, link, start + link.Length, 0);
    }

    /// <summary>
    /// <paramref name="candidate"/> as a link destination when it is one absolute address with an allowed scheme, or
    /// <see langword="null"/>.
    /// </summary>
    private static string? LinkAddress(string candidate)
    {
        if (candidate.Length == 0
            || candidate.Any(character => char.IsWhiteSpace(character) || char.IsControl(character) || character is '<' or '>' or '\\'))
        {
            return null;
        }
        var colon = candidate.IndexOf(':', StringComparison.Ordinal);
        if (colon <= 0
            || !s_linkSchemes.Contains(candidate[..colon])
            || !Uri.TryCreate(candidate, UriKind.Absolute, out var uri)
            || !string.Equals(uri.Scheme, candidate[..colon], StringComparison.OrdinalIgnoreCase)
            || uri.Host.Length == 0)
        {
            return null;
        }
        return ParenthesesPair(candidate) ? candidate : "<" + candidate + ">";
    }

    /// <summary>Whether every <c>(</c> in <paramref name="address"/> is closed by a <c>)</c> after it, and the other way round.</summary>
    private static bool ParenthesesPair(string address)
    {
        var depth = 0;
        foreach (var character in address)
        {
            if (character == '(')
            {
                depth++;
            }
            else if (character == ')' && --depth < 0)
            {
                return false;
            }
        }
        return depth == 0;
    }
}

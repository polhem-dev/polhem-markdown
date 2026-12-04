using System.Globalization;

namespace Polhem.Markdown.FrontMatter;

/// <summary>What the YAML and TOML readers of front matter share: lines, quotes, comments, flow collections and fields.</summary>
internal static class FrontMatterText
{
    /// <summary>The lines of <paramref name="text"/>, without their line endings.</summary>
    public static List<string> Lines(string text) =>
        text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n').ToList();

    public static MarkdownFrontMatterField Single(string key, string text) =>
        new(key, MarkdownFrontMatterValueKind.Text, text, text.Length == 0 ? [] : [text]);

    public static MarkdownFrontMatterField List(string key, IReadOnlyList<string> items) =>
        new(key, MarkdownFrontMatterValueKind.List, string.Join(", ", items), items);

    public static MarkdownFrontMatterField Nested(string key, string text) =>
        new(key, MarkdownFrontMatterValueKind.Nested, text, []);

    /// <summary>
    /// The position of the quote that closes the one at <paramref name="start"/>, or -1. With
    /// <paramref name="escapes"/> a backslash escapes the next character; without, a doubled quote is one quote, as in
    /// YAML's single-quoted scalars, unless <paramref name="doubledQuotes"/> is off, as in TOML's literal strings.
    /// </summary>
    public static int QuoteEnd(string text, int start, bool escapes, bool doubledQuotes = true)
    {
        var quote = text[start];
        for (var index = start + 1; index < text.Length; index++)
        {
            if (escapes && text[index] == '\\')
            {
                index++;
            }
            else if (text[index] == quote)
            {
                if (!escapes && doubledQuotes && index + 1 < text.Length && text[index + 1] == quote)
                {
                    index++;
                    continue;
                }
                return index;
            }
        }
        return -1;
    }

    /// <summary><paramref name="text"/> without a comment that starts with <c>#</c> after white space, and trimmed.</summary>
    public static string WithoutComment(string text)
    {
        for (var index = 0; index < text.Length; index++)
        {
            if (text[index] == '#' && (index == 0 || text[index - 1] is ' ' or '\t'))
            {
                return text[..index].Trim();
            }
        }
        return text.Trim();
    }

    /// <summary>
    /// The position after the bracket that closes the flow collection at the start of <paramref name="text"/>, or -1
    /// when it is not closed. Quotes and comments inside it are skipped.
    /// </summary>
    public static int FlowEnd(string text, bool yaml)
    {
        var depth = 0;
        for (var index = 0; index < text.Length; index++)
        {
            var c = text[index];
            switch (c)
            {
                case '"' or '\'' when StartsValue(text, index):
                    var end = QuoteEnd(text, index, escapes: c == '"', doubledQuotes: yaml);
                    if (end < 0)
                    {
                        return -1;
                    }
                    index = end;
                    break;
                case '#' when index > 0 && text[index - 1] is ' ' or '\t' or '\n' or ',' or '[':
                    var lineEnd = text.IndexOf('\n', index);
                    if (lineEnd < 0)
                    {
                        return -1;
                    }
                    index = lineEnd;
                    break;
                case '[' or '{':
                    depth++;
                    break;
                case ']' or '}':
                    depth--;
                    if (depth == 0)
                    {
                        return index + 1;
                    }
                    if (depth < 0)
                    {
                        return -1;
                    }
                    break;
            }
        }
        return -1;
    }

    /// <summary>The parts of the inside of a flow collection, split at its top-level commas, without comments.</summary>
    public static List<string> SplitFlow(string text, bool yaml)
    {
        var parts = new List<string>();
        var depth = 0;
        var current = new System.Text.StringBuilder();
        for (var index = 0; index < text.Length; index++)
        {
            var c = text[index];
            if (c is '"' or '\'' && StartsValue(text, index))
            {
                var end = QuoteEnd(text, index, escapes: c == '"', doubledQuotes: yaml);
                end = end < 0 ? text.Length - 1 : end;
                current.Append(text, index, end - index + 1);
                index = end;
                continue;
            }
            if (c == '#' && (index == 0 || text[index - 1] is ' ' or '\t' or '\n' or ','))
            {
                var lineEnd = text.IndexOf('\n', index);
                index = lineEnd < 0 ? text.Length : lineEnd;
                current.Append('\n');
                continue;
            }
            if (c is '[' or '{')
            {
                depth++;
            }
            else if (c is ']' or '}')
            {
                depth--;
            }
            else if (c == ',' && depth == 0)
            {
                parts.Add(current.ToString());
                current.Clear();
                continue;
            }
            current.Append(c);
        }
        parts.Add(current.ToString());
        return parts;
    }

    /// <summary>
    /// Whether the character at <paramref name="index"/> starts a value of a flow collection, where a quote opens a
    /// string; elsewhere, as in <c>[don't]</c>, it is part of a plain value.
    /// </summary>
    private static bool StartsValue(string text, int index)
    {
        var before = index - 1;
        while (before >= 0 && text[before] is ' ' or '\t' or '\n')
        {
            before--;
        }
        return before < 0 || text[before] is '[' or '{' or ',' or ':' or '=';
    }

    /// <summary>Reads <paramref name="length"/> hexadecimal digits at <paramref name="start"/>.</summary>
    public static bool TryHex(string text, int start, int length, out int value)
    {
        value = 0;
        return start + length <= text.Length
            && int.TryParse(text.AsSpan(start, length), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value);
    }
}

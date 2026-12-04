using System.Globalization;
using System.Text;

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
        var index = start + 1;
        while (index < text.Length)
        {
            var c = text[index];
            if (escapes && c == '\\')
            {
                index += 2;
            }
            else if (c != quote)
            {
                index++;
            }
            else if (escapes || !doubledQuotes || index + 1 >= text.Length || text[index + 1] != quote)
            {
                return index;
            }
            else
            {
                index += 2;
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
        var index = 0;
        while (index < text.Length)
        {
            var c = text[index];
            if (IsQuoteStart(text, index))
            {
                var end = QuoteEnd(text, index, escapes: c == '"', doubledQuotes: yaml);
                if (end < 0)
                {
                    return -1;
                }
                index = end + 1;
                continue;
            }
            if (IsCommentStart(text, index))
            {
                var lineEnd = text.IndexOf('\n', index);
                if (lineEnd < 0)
                {
                    return -1;
                }
                index = lineEnd + 1;
                continue;
            }
            depth += Depth(c);
            if (c is ']' or '}' && depth <= 0)
            {
                return depth == 0 ? index + 1 : -1;
            }
            index++;
        }
        return -1;
    }

    /// <summary>The parts of the inside of a flow collection, split at its top-level commas, without comments.</summary>
    public static List<string> SplitFlow(string text, bool yaml)
    {
        var parts = new List<string>();
        var depth = 0;
        var current = new StringBuilder();
        var index = 0;
        while (index < text.Length)
        {
            var c = text[index];
            if (IsQuoteStart(text, index))
            {
                var end = QuoteEnd(text, index, escapes: c == '"', doubledQuotes: yaml);
                end = end < 0 ? text.Length - 1 : end;
                current.Append(text, index, end - index + 1);
                index = end + 1;
                continue;
            }
            if (IsCommentStart(text, index))
            {
                var lineEnd = text.IndexOf('\n', index);
                index = lineEnd < 0 ? text.Length : lineEnd + 1;
                current.Append('\n');
                continue;
            }
            index++;
            depth += Depth(c);
            if (c == ',' && depth == 0)
            {
                parts.Add(current.ToString());
                current.Clear();
            }
            else
            {
                current.Append(c);
            }
        }
        parts.Add(current.ToString());
        return parts;
    }

    private static int Depth(char c) => c switch
    {
        '[' or '{' => 1,
        ']' or '}' => -1,
        _ => 0,
    };

    private static bool IsQuoteStart(string text, int index) => text[index] is '"' or '\'' && StartsValue(text, index);

    /// <summary>Whether a <c>#</c> at <paramref name="index"/> starts a comment: it follows white space or punctuation that ends a value.</summary>
    private static bool IsCommentStart(string text, int index) =>
        text[index] == '#' && (index == 0 || text[index - 1] is ' ' or '\t' or '\n' or ',' or '[');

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

    /// <summary>
    /// The value of a double-quoted string's text with its escapes resolved: the single-character escapes in
    /// <paramref name="simple"/>, written as pairs of the escaped character and what it stands for; <c>\xHH</c> when
    /// <paramref name="hexByte"/>; and <c>\uHHHH</c> and <c>\UHHHHHHHH</c>. Any other escaped character stands for itself.
    /// </summary>
    public static string Unescape(string text, string simple, bool hexByte)
    {
        var result = new StringBuilder(text.Length);
        var index = 0;
        while (index < text.Length)
        {
            var c = text[index++];
            if (c != '\\' || index >= text.Length)
            {
                result.Append(c);
                continue;
            }
            var escape = text[index++];
            var length = escape switch
            {
                'x' when hexByte => 2,
                'u' => 4,
                'U' => 8,
                _ => 0,
            };
            if (length > 0 && TryHex(text, index, length, out var value) && (length < 8 || IsScalarValue(value)))
            {
                result.Append(length < 8 ? ((char)value).ToString() : char.ConvertFromUtf32(value));
                index += length;
            }
            else
            {
                result.Append(Simple(simple, escape));
            }
        }
        return result.ToString();
    }

    private static char Simple(string simple, char escape)
    {
        for (var pair = 0; pair + 1 < simple.Length; pair += 2)
        {
            if (simple[pair] == escape)
            {
                return simple[pair + 1];
            }
        }
        return escape;
    }

    private static bool IsScalarValue(int value) => value <= 0x10FFFF && (value < 0xD800 || value > 0xDFFF);

    /// <summary>Reads <paramref name="length"/> hexadecimal digits at <paramref name="start"/>.</summary>
    public static bool TryHex(string text, int start, int length, out int value)
    {
        value = 0;
        return start + length <= text.Length
            && int.TryParse(text.AsSpan(start, length), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value);
    }
}

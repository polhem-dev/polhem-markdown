using System.Text;
using System.Text.RegularExpressions;

namespace Polhem.Markdown.FrontMatter;

/// <summary>
/// Reads the common subset of TOML that front matter is written in: top-level <c>key = value</c> lines whose values are
/// strings of the four kinds, numbers, Booleans, dates and arrays of those. An array of arrays or of tables, an inline
/// table, and a table (<c>[name]</c> or <c>[[name]]</c>) with its keys are each one field that keeps its source text.
/// </summary>
/// <remarks>
/// A line that is not a key and a value, a string that is not closed, a value that is not one of these, or a key written
/// twice makes the whole front matter unreadable: <see cref="Read"/> returns <see langword="null"/> and the viewers show
/// the block as code.
/// </remarks>
internal static partial class TomlFrontMatterReader
{
    /// <summary>The fields of <paramref name="toml"/>, or <see langword="null"/> when it cannot be read.</summary>
    public static IReadOnlyList<MarkdownFrontMatterField>? Read(string toml)
    {
        var lines = FrontMatterText.Lines(toml);
        var fields = new List<MarkdownFrontMatterField>();
        var keys = new HashSet<string>(StringComparer.Ordinal);
        var tables = new Dictionary<string, int>(StringComparer.Ordinal);
        var index = 0;
        while (index < lines.Count)
        {
            var line = lines[index].Trim();
            if (line.Length == 0 || line[0] == '#')
            {
                index++;
                continue;
            }
            if (line[0] == '[')
            {
                if (!Table(lines, ref index, fields, keys, tables))
                {
                    return null;
                }
                continue;
            }
            index++;
            if (!TryKey(line, out var key, out var rest) || !keys.Add(key) || Value(key, rest, lines, ref index) is not { } field)
            {
                return null;
            }
            fields.Add(field);
        }
        return fields;
    }

    /// <summary>
    /// A table and the lines under it, up to the next table: one field named by the table, whose text is those lines. The
    /// tables of an array of tables (<c>[[name]]</c>) are one field, with their headers.
    /// </summary>
    private static bool Table(List<string> lines, ref int index, List<MarkdownFrontMatterField> fields, HashSet<string> keys, Dictionary<string, int> tables)
    {
        var match = TableHeader().Match(lines[index].Trim());
        if (!match.Success)
        {
            return false;
        }
        var isArray = match.Groups["open"].Value == "[[";
        if (isArray != (match.Groups["close"].Value == "]]"))
        {
            return false;
        }
        var name = TableName(match.Groups["name"].Value.Trim());
        if (name is null)
        {
            return false;
        }
        var header = lines[index].Trim();
        index++;
        var body = new List<string>();
        while (index < lines.Count && !TableHeader().IsMatch(lines[index].Trim()))
        {
            body.Add(lines[index]);
            index++;
        }
        while (body.Count > 0 && body[^1].Trim().Length == 0)
        {
            body.RemoveAt(body.Count - 1);
        }
        var text = string.Join("\n", body).Trim('\n');
        if (isArray)
        {
            text = header + (text.Length > 0 ? "\n" + text : "");
            if (tables.TryGetValue(name, out var at) && at >= 0)
            {
                fields[at] = FrontMatterText.Nested(name, fields[at].Text + "\n\n" + text);
                return true;
            }
        }
        if (!keys.Add(name))
        {
            return false;
        }
        tables[name] = isArray ? fields.Count : -1;
        fields.Add(FrontMatterText.Nested(name, text));
        return true;
    }

    /// <summary>A table's name, its parts unquoted and joined with dots, or <see langword="null"/>.</summary>
    private static string? TableName(string name)
    {
        var parts = new List<string>();
        var rest = name;
        while (true)
        {
            if (!TryKeyPart(rest, out var part, out rest))
            {
                return null;
            }
            parts.Add(part);
            rest = rest.TrimStart();
            if (rest.Length == 0)
            {
                return string.Join(".", parts);
            }
            if (rest[0] != '.')
            {
                return null;
            }
            rest = rest[1..].TrimStart();
        }
    }

    private static MarkdownFrontMatterField? Value(string key, string rest, List<string> lines, ref int index)
    {
        if (rest.StartsWith("\"\"\"", StringComparison.Ordinal) || rest.StartsWith("'''", StringComparison.Ordinal))
        {
            return MultilineString(rest, lines, ref index) is { } multiline ? FrontMatterText.Single(key, multiline) : null;
        }
        if (rest[0] is '"' or '\'')
        {
            var end = FrontMatterText.QuoteEnd(rest, 0, escapes: rest[0] == '"', doubledQuotes: false);
            if (end < 0 || !IsEndOfLine(rest[(end + 1)..]))
            {
                return null;
            }
            return FrontMatterText.Single(key, rest[0] == '"' ? Basic(rest[1..end]) : rest[1..end]);
        }
        if (rest[0] is '[' or '{')
        {
            var text = new StringBuilder(rest);
            int closed;
            while ((closed = FrontMatterText.FlowEnd(text.ToString(), yaml: false)) < 0)
            {
                if (rest[0] == '{' || index >= lines.Count)
                {
                    return null;
                }
                text.Append('\n').Append(lines[index].Trim());
                index++;
            }
            var flow = text.ToString();
            if (!IsEndOfLine(flow[closed..]))
            {
                return null;
            }
            flow = flow[..closed];
            return rest[0] == '[' && ArrayItems(flow) is { } items
                ? FrontMatterText.List(key, items)
                : FrontMatterText.Nested(key, flow);
        }
        var bare = FrontMatterText.WithoutComment(rest);
        return BareValue().IsMatch(bare) ? FrontMatterText.Single(key, bare) : null;
    }

    /// <summary>The items of an array whose items are strings or bare values, or <see langword="null"/>.</summary>
    private static List<string>? ArrayItems(string array)
    {
        var items = new List<string>();
        foreach (var part in FrontMatterText.SplitFlow(array[1..^1], yaml: false))
        {
            var value = part.Trim();
            if (value.Length == 0)
            {
                continue;
            }
            if (value[0] is '"' or '\'')
            {
                var end = FrontMatterText.QuoteEnd(value, 0, escapes: value[0] == '"', doubledQuotes: false);
                if (end != value.Length - 1)
                {
                    return null;
                }
                items.Add(value[0] == '"' ? Basic(value[1..end]) : value[1..end]);
            }
            else if (BareValue().IsMatch(value))
            {
                items.Add(value);
            }
            else
            {
                return null;
            }
        }
        return items;
    }

    /// <summary>A string between <c>"""</c> or <c>'''</c>, which may span lines; a line break right after the opening is dropped.</summary>
    private static string? MultilineString(string first, List<string> lines, ref int index)
    {
        var delimiter = first[..3];
        var text = new StringBuilder(first[3..]);
        var close = Close(text.ToString(), delimiter);
        var opened = true;
        while (close < 0)
        {
            if (index >= lines.Count)
            {
                return null;
            }
            if (!(opened && text.Length == 0))
            {
                text.Append('\n');
            }
            opened = false;
            text.Append(lines[index]);
            index++;
            close = Close(text.ToString(), delimiter);
        }
        var all = text.ToString();
        if (!IsEndOfLine(all[(close + 3)..]))
        {
            return null;
        }
        var content = all[..close];
        return delimiter == "\"\"\"" ? Basic(LineEndingBackslashes().Replace(content, "")) : content;
    }

    private static int Close(string text, string delimiter)
    {
        for (var index = 0; index + 3 <= text.Length; index++)
        {
            if (delimiter[0] == '"' && text[index] == '\\')
            {
                index++;
                continue;
            }
            if (string.CompareOrdinal(text, index, delimiter, 0, 3) == 0)
            {
                // Up to two quotes may end the content just before the delimiter.
                for (var extra = 0; extra < 2 && index + 3 < text.Length && text[index + 3] == delimiter[0]; extra++)
                {
                    index++;
                }
                return index;
            }
        }
        return -1;
    }

    /// <summary>The value of a basic string's text, with its escapes resolved.</summary>
    private static string Basic(string text)
    {
        var result = new StringBuilder(text.Length);
        for (var index = 0; index < text.Length; index++)
        {
            var c = text[index];
            if (c != '\\' || index + 1 >= text.Length)
            {
                result.Append(c);
                continue;
            }
            index++;
            switch (text[index])
            {
                case 'n':
                    result.Append('\n');
                    break;
                case 't':
                    result.Append('\t');
                    break;
                case 'r':
                    result.Append('\r');
                    break;
                case 'b':
                    result.Append('\b');
                    break;
                case 'f':
                    result.Append('\f');
                    break;
                case 'e':
                    result.Append('\u001b');
                    break;
                case 'u' when FrontMatterText.TryHex(text, index + 1, 4, out var value):
                    result.Append((char)value);
                    index += 4;
                    break;
                case 'U' when FrontMatterText.TryHex(text, index + 1, 8, out var value) && value <= 0x10FFFF && (value < 0xD800 || value > 0xDFFF):
                    result.Append(char.ConvertFromUtf32(value));
                    index += 8;
                    break;
                default:
                    result.Append(text[index]);
                    break;
            }
        }
        return result.ToString();
    }

    /// <summary>Reads <c>key = rest</c>, with the key bare, quoted or dotted.</summary>
    private static bool TryKey(string line, out string key, out string rest)
    {
        key = "";
        rest = "";
        var parts = new List<string>();
        var remaining = line;
        while (true)
        {
            if (!TryKeyPart(remaining, out var part, out remaining))
            {
                return false;
            }
            parts.Add(part);
            remaining = remaining.TrimStart();
            if (remaining.Length == 0)
            {
                return false;
            }
            if (remaining[0] == '=')
            {
                key = string.Join(".", parts);
                rest = remaining[1..].Trim();
                return rest.Length > 0;
            }
            if (remaining[0] != '.')
            {
                return false;
            }
            remaining = remaining[1..].TrimStart();
        }
    }

    /// <summary>Reads one part of a key: bare letters, digits, <c>_</c> and <c>-</c>, or a quoted string.</summary>
    private static bool TryKeyPart(string text, out string part, out string rest)
    {
        part = "";
        rest = "";
        if (text.Length == 0)
        {
            return false;
        }
        if (text[0] is '"' or '\'')
        {
            var end = FrontMatterText.QuoteEnd(text, 0, escapes: text[0] == '"', doubledQuotes: false);
            if (end < 0)
            {
                return false;
            }
            part = text[0] == '"' ? Basic(text[1..end]) : text[1..end];
            rest = text[(end + 1)..];
            return true;
        }
        var length = 0;
        while (length < text.Length && (char.IsAsciiLetterOrDigit(text[length]) || text[length] is '_' or '-'))
        {
            length++;
        }
        part = text[..length];
        rest = text[length..];
        return length > 0;
    }

    private static bool IsEndOfLine(string text)
    {
        var trimmed = text.TrimStart();
        return trimmed.Length == 0 || trimmed[0] == '#';
    }

    /// <summary>A number, a Boolean, or a date or time, which TOML writes without quotes.</summary>
    [GeneratedRegex(@"^(true|false|[+-]?(inf|nan)|[+-]?[0-9][0-9_]*(\.[0-9_]+)?([eE][+-]?[0-9_]+)?|0x[0-9A-Fa-f_]+|0o[0-7_]+|0b[01_]+|[0-9]{4}-[0-9]{2}-[0-9]{2}([Tt ][0-9]{2}:[0-9]{2}(:[0-9]{2}(\.[0-9]+)?)?)?([Zz]|[+-][0-9]{2}:[0-9]{2})?|[0-9]{2}:[0-9]{2}(:[0-9]{2}(\.[0-9]+)?)?)$", RegexOptions.CultureInvariant)]
    private static partial Regex BareValue();

    [GeneratedRegex(@"^(?<open>\[\[?)(?<name>[^\[\]]+)(?<close>\]\]?)\s*(#.*)?$", RegexOptions.CultureInvariant)]
    private static partial Regex TableHeader();

    /// <summary>A backslash at the end of a line of a multi-line basic string, which removes the line break and the white space after it.</summary>
    [GeneratedRegex(@"\\[ \t]*\n\s*", RegexOptions.CultureInvariant)]
    private static partial Regex LineEndingBackslashes();
}

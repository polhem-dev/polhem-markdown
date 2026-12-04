using System.Text;

namespace Polhem.Markdown.FrontMatter;

/// <summary>
/// Reads the common subset of YAML that front matter is written in: a map of top-level keys whose values are plain,
/// single-quoted or double-quoted scalars, block scalars (<c>|</c>, <c>&gt;</c>), and block or flow lists of scalars. A
/// value with more structure, such as a nested map or a list of maps, is kept as its source text.
/// </summary>
/// <remarks>
/// Anything outside the subset that would change what a field means, such as a line that is not a key at the top
/// level, an unclosed quote or a key written twice, makes the whole front matter unreadable: <see cref="Read"/> returns
/// <see langword="null"/> and the viewers show the block as code. Anchors, aliases and tags are kept as text.
/// </remarks>
internal static class YamlFrontMatterReader
{
    /// <summary>The fields of <paramref name="yaml"/>, or <see langword="null"/> when it cannot be read.</summary>
    public static IReadOnlyList<MarkdownFrontMatterField>? Read(string yaml)
    {
        var lines = FrontMatterText.Lines(yaml);
        var fields = new List<MarkdownFrontMatterField>();
        var keys = new HashSet<string>(StringComparer.Ordinal);
        var index = 0;
        while (index < lines.Count)
        {
            var line = lines[index];
            if (IsBlankOrComment(line))
            {
                index++;
                continue;
            }
            if (char.IsWhiteSpace(line[0]) || !TryKey(line, out var key, out var rest) || !keys.Add(key))
            {
                return null;
            }
            index++;
            var field = Value(key, rest, lines, ref index);
            if (field is null)
            {
                return null;
            }
            fields.Add(field);
        }
        return fields;
    }

    private static MarkdownFrontMatterField? Value(string key, string rest, IReadOnlyList<string> lines, ref int index)
    {
        if (rest.Length == 0 || rest[0] == '#')
        {
            return Block(key, lines, ref index);
        }
        if (rest[0] is '|' or '>')
        {
            return BlockScalar(key, rest, lines, ref index);
        }
        if (rest[0] is '[' or '{')
        {
            var flow = Flow(rest, lines, ref index);
            if (flow is null)
            {
                return null;
            }
            return rest[0] == '[' && FlowItems(flow) is { } items
                ? FrontMatterText.List(key, items)
                : FrontMatterText.Nested(key, flow);
        }
        return Scalar(rest, lines, ref index) is { } text ? FrontMatterText.Single(key, text) : null;
    }

    /// <summary>
    /// A value on the lines under its key: a block list of scalars, or anything else indented under it, kept as text.
    /// A key with nothing under it has an empty value.
    /// </summary>
    private static MarkdownFrontMatterField? Block(string key, IReadOnlyList<string> lines, ref int index)
    {
        var block = new List<string>();
        var end = index;
        for (var at = index; at < lines.Count; at++)
        {
            var line = lines[at];
            if (IsBlankOrComment(line))
            {
                continue;
            }

            // A block list may start at the key's own indentation.
            if (!char.IsWhiteSpace(line[0]) && !IsListItem(line))
            {
                break;
            }
            end = at + 1;
        }
        for (var at = index; at < end; at++)
        {
            block.Add(lines[at]);
        }
        index = end;

        var content = block.Where(line => !IsBlankOrComment(line)).ToList();
        if (content.Count == 0)
        {
            return FrontMatterText.Single(key, "");
        }
        var indent = content.Min(Indent);
        var text = string.Join("\n", block.Select(line => line.Length >= indent ? line[indent..] : line.TrimStart())).Trim('\n');
        return ListOfScalars(content.Select(line => line[indent..]).ToList()) is { } items
            ? FrontMatterText.List(key, items)
            : FrontMatterText.Nested(key, text);
    }

    /// <summary>The items of a block list whose items are each one scalar on one line, or <see langword="null"/>.</summary>
    private static List<string>? ListOfScalars(List<string> lines)
    {
        var items = new List<string>(lines.Count);
        foreach (var line in lines)
        {
            if (!IsListItem(line))
            {
                return null;
            }
            var value = line[1..].Trim();
            if (value.Length == 0 || value[0] is '[' or '{' or '|' or '>' || IsListItem(value) || MapSeparator(value) >= 0)
            {
                return null;
            }
            var index = 0;
            if (Scalar(value, [], ref index) is not { } text)
            {
                return null;
            }
            items.Add(text);
        }
        return items;
    }

    private static bool IsListItem(string line) => line.Length > 0 && line[0] == '-' && (line.Length == 1 || line[1] is ' ' or '\t');

    /// <summary>A block scalar: the indented lines under a <c>|</c> or <c>&gt;</c>, kept or folded.</summary>
    private static MarkdownFrontMatterField? BlockScalar(string key, string header, IReadOnlyList<string> lines, ref int index)
    {
        var indicators = FrontMatterText.WithoutComment(header);
        if (indicators.Length > 3 || indicators[1..].Any(c => c is not ('+' or '-' or (>= '1' and <= '9'))))
        {
            return null;
        }
        var body = new List<string>();
        while (index < lines.Count && (lines[index].Length == 0 || char.IsWhiteSpace(lines[index][0])))
        {
            body.Add(lines[index]);
            index++;
        }
        while (body.Count > 0 && body[^1].Trim().Length == 0)
        {
            body.RemoveAt(body.Count - 1);
        }
        if (body.Count == 0)
        {
            return FrontMatterText.Single(key, "");
        }
        var indent = body.Where(line => line.Trim().Length > 0).Min(Indent);
        var content = body.Select(line => line.Length >= indent ? line[indent..] : "").ToList();
        if (header[0] == '|')
        {
            return FrontMatterText.Single(key, string.Join("\n", content));
        }

        // Folded: lines join with a space, and a blank line is a line break.
        var folded = new StringBuilder();
        foreach (var line in content)
        {
            if (line.Length == 0)
            {
                folded.Append('\n');
            }
            else
            {
                if (folded.Length > 0 && folded[^1] != '\n')
                {
                    folded.Append(' ');
                }
                folded.Append(line);
            }
        }
        return FrontMatterText.Single(key, folded.ToString());
    }

    /// <summary>
    /// A flow collection (<c>[…]</c> or <c>{…}</c>), which may continue on indented lines, as written, or
    /// <see langword="null"/> when it is not closed.
    /// </summary>
    private static string? Flow(string first, IReadOnlyList<string> lines, ref int index)
    {
        var text = new StringBuilder(first);
        while (true)
        {
            var closed = FrontMatterText.FlowEnd(text.ToString(), yaml: true);
            if (closed >= 0)
            {
                var after = text.ToString()[closed..].Trim();
                return after.Length == 0 || after[0] == '#' ? text.ToString()[..closed].Trim() : null;
            }
            if (index >= lines.Count || (lines[index].Length > 0 && !char.IsWhiteSpace(lines[index][0])))
            {
                return null;
            }
            text.Append('\n').Append(lines[index].Trim());
            index++;
        }
    }

    /// <summary>The items of a flow list whose items are scalars, or <see langword="null"/>.</summary>
    private static List<string>? FlowItems(string flow)
    {
        var items = new List<string>();
        foreach (var part in FrontMatterText.SplitFlow(flow[1..^1], yaml: true))
        {
            var value = part.Trim();
            if (value.Length == 0)
            {
                continue;
            }
            var index = 0;
            if (value[0] is '[' or '{' || MapSeparator(value) >= 0 || Scalar(value, [], ref index) is not { } text)
            {
                return null;
            }
            items.Add(text);
        }
        return items;
    }

    /// <summary>
    /// A scalar that starts <paramref name="first"/>: quoted, which may continue on the next lines, or plain, which
    /// continues on the indented lines after it. <see langword="null"/> when a quote is not closed or text follows it.
    /// </summary>
    private static string? Scalar(string first, IReadOnlyList<string> lines, ref int index)
    {
        if (first[0] is '"' or '\'')
        {
            var text = first;
            while (true)
            {
                var end = FrontMatterText.QuoteEnd(text, 0, escapes: first[0] == '"');
                if (end >= 0)
                {
                    var after = text[(end + 1)..].Trim();
                    if (after.Length > 0 && after[0] != '#')
                    {
                        return null;
                    }
                    return first[0] == '"' ? DoubleQuoted(text[1..end]) : text[1..end].Replace("''", "'", StringComparison.Ordinal);
                }
                if (index >= lines.Count || (lines[index].Length > 0 && !char.IsWhiteSpace(lines[index][0])))
                {
                    return null;
                }

                // A quoted scalar folds its line breaks into spaces, and a blank line into a line break.
                var next = lines[index].Trim();
                text += next.Length == 0 ? "\n" : (text.EndsWith('\n') ? "" : " ") + next;
                index++;
            }
        }

        var plain = new StringBuilder(FrontMatterText.WithoutComment(first));
        while (index < lines.Count && lines[index].Length > 0 && char.IsWhiteSpace(lines[index][0]) && !IsBlankOrComment(lines[index]))
        {
            plain.Append(' ').Append(FrontMatterText.WithoutComment(lines[index].Trim()));
            index++;
        }
        return plain.ToString();
    }

    private static string DoubleQuoted(string text)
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
                case '0':
                    result.Append('\0');
                    break;
                case 'x' when FrontMatterText.TryHex(text, index + 1, 2, out var value):
                    result.Append((char)value);
                    index += 2;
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
                    // `\\`, `\"`, `\/` and an escaped space or tab are the character itself.
                    result.Append(text[index]);
                    break;
            }
        }
        return result.ToString();
    }

    /// <summary>Reads <c>key: rest</c>, with the key plain or quoted.</summary>
    private static bool TryKey(string line, out string key, out string rest)
    {
        key = "";
        rest = "";
        if (line[0] is '"' or '\'')
        {
            var end = FrontMatterText.QuoteEnd(line, 0, escapes: line[0] == '"');
            if (end < 0)
            {
                return false;
            }
            var after = line[(end + 1)..].TrimStart();
            if (after.Length == 0 || after[0] != ':' || (after.Length > 1 && after[1] is not (' ' or '\t')))
            {
                return false;
            }
            key = line[0] == '"' ? DoubleQuoted(line[1..end]) : line[1..end].Replace("''", "'", StringComparison.Ordinal);
            rest = after[1..].Trim();
            return true;
        }
        if (line[0] is '-' or '[' or '{' or '#' or '?' or '&' or '*' or '!' or '|' or '>' or '%' or '@' or '`')
        {
            return false;
        }
        var colon = MapSeparator(line);
        if (colon <= 0)
        {
            return false;
        }
        key = line[..colon].TrimEnd();
        rest = line[(colon + 1)..].Trim();
        return true;
    }

    /// <summary>The position of the first <c>:</c> followed by white space or the end, the separator of a map entry.</summary>
    private static int MapSeparator(string text)
    {
        for (var index = 0; index < text.Length; index++)
        {
            if (text[index] == ':' && (index + 1 == text.Length || text[index + 1] is ' ' or '\t'))
            {
                return index;
            }
            if (text[index] == '#' && index > 0 && text[index - 1] is ' ' or '\t')
            {
                return -1;
            }
        }
        return -1;
    }

    private static int Indent(string line)
    {
        var count = 0;
        while (count < line.Length && line[count] is ' ' or '\t')
        {
            count++;
        }
        return count;
    }

    private static bool IsBlankOrComment(string line)
    {
        var trimmed = line.AsSpan().TrimStart();
        return trimmed.IsEmpty || trimmed[0] == '#';
    }
}

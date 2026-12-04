using Markdig.Extensions.Yaml;
using Markdig.Syntax;
using Polhem.Markdown.FrontMatter;

namespace Polhem.Markdown;

/// <summary>
/// The front matter of a Markdown text: the fields of the YAML (<c>---</c>) or TOML (<c>+++</c>) block at its very top,
/// read without rendering the text, for example to title a tab or a window.
/// </summary>
/// <remarks>
/// <para>
/// The viewers hide front matter unless <see cref="MarkdownOptions.ShowFrontMatter"/> is set, and read it the same way.
/// The readers take the common subset of each language: top-level keys with strings, numbers, dates and Booleans,
/// quoted or not, block and flow lists of such values, and YAML's block scalars (<c>|</c> and <c>&gt;</c>). A nested map,
/// a TOML table or a list of maps is a <see cref="MarkdownFrontMatterValueKind.Nested"/> field that keeps its source
/// text.
/// </para>
/// <para>
/// Front matter that cannot be read, such as a line that is not a key and a value, or a key written twice, has a
/// <see cref="Format"/> but no fields. Reading never throws for what the text contains.
/// </para>
/// </remarks>
public sealed class MarkdownFrontMatter
{
    private static readonly MarkdownFrontMatter s_none = new(MarkdownFrontMatterFormat.None, []);

    private MarkdownFrontMatter(MarkdownFrontMatterFormat format, IReadOnlyList<MarkdownFrontMatterField> fields)
    {
        Format = format;
        Fields = fields;
    }

    /// <summary>Gets the form of the front matter, or <see cref="MarkdownFrontMatterFormat.None"/> when the text has none.</summary>
    public MarkdownFrontMatterFormat Format { get; }

    /// <summary>Gets the fields, in the order they are written; none when the front matter cannot be read.</summary>
    public IReadOnlyList<MarkdownFrontMatterField> Fields { get; }

    /// <summary>
    /// Gets the text of the <c>title</c> field when it is a single value that is not empty, or <see langword="null"/>.
    /// </summary>
    public string? Title => GetField("title") is { Kind: MarkdownFrontMatterValueKind.Text, Text.Length: > 0 } title ? title.Text : null;

    /// <summary>
    /// Reads the front matter of <paramref name="markdown"/>, as the viewers find it: a block that starts on the first
    /// line of the text.
    /// </summary>
    /// <param name="markdown">The Markdown text.</param>
    /// <returns>The front matter; one with no fields and <see cref="MarkdownFrontMatterFormat.None"/> when there is none.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="markdown"/> is <see langword="null"/>.</exception>
    public static MarkdownFrontMatter Read(string markdown)
    {
        ArgumentNullException.ThrowIfNull(markdown);
        return MarkdownParser.Parse(markdown) is { Count: > 0 } document ? Of(document[0]) : s_none;
    }

    /// <summary>
    /// Gets the field with <paramref name="key"/>, compared without regard to case, as static site generators such as
    /// Hugo compare them; or <see langword="null"/>.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <returns>The field, or <see langword="null"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> is <see langword="null"/>.</exception>
    public MarkdownFrontMatterField? GetField(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        foreach (var field in Fields)
        {
            if (string.Equals(field.Key, key, StringComparison.OrdinalIgnoreCase))
            {
                return field;
            }
        }
        return null;
    }

    /// <summary>The front matter of a text whose first block is <paramref name="block"/>.</summary>
    internal static MarkdownFrontMatter Of(Block block)
    {
        var (format, fields) = block switch
        {
            YamlFrontMatterBlock yaml => (MarkdownFrontMatterFormat.Yaml, YamlFrontMatterReader.Read(yaml.Lines.ToString())),
            TomlFrontMatterBlock toml => (MarkdownFrontMatterFormat.Toml, TomlFrontMatterReader.Read(toml.Lines.ToString())),
            _ => (MarkdownFrontMatterFormat.None, []),
        };
        return format == MarkdownFrontMatterFormat.None ? s_none : new(format, fields ?? []) { IsMalformed = fields is null };
    }

    /// <summary>Whether the text has front matter that could not be read.</summary>
    internal bool IsMalformed { get; private init; }
}

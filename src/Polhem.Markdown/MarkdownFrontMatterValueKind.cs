namespace Polhem.Markdown;

/// <summary>What the value of a front matter field is.</summary>
public enum MarkdownFrontMatterValueKind
{
    /// <summary>One value, such as a string, a number, a date or a Boolean, as text.</summary>
    Text,

    /// <summary>A list of values, each one text.</summary>
    List,

    /// <summary>
    /// A value with structure of its own, such as a map, a TOML table or a list of maps, which is kept as the source text
    /// it was written with.
    /// </summary>
    Nested,
}

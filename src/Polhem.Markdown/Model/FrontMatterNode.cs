namespace Polhem.Markdown.Model;

/// <summary>
/// The front matter of a text, shown at its top when <see cref="MarkdownOptions.ShowFrontMatter"/> is set:
/// <see cref="Title"/> in the style of a level-one heading, <see cref="Byline"/> (the date and the authors) and
/// <see cref="Tags"/> in a line of small text under it, and <see cref="Fields"/>, the other fields, in a list of keys and
/// values that the viewers show behind a toggle. Any part may be empty.
/// </summary>
/// <remarks>
/// It is not a heading: it has no id and is not in <see cref="DocumentNode.Headings"/>.
/// </remarks>
internal sealed record FrontMatterNode(
    SourceRange Range,
    string Title,
    IReadOnlyList<string> Byline,
    IReadOnlyList<string> Tags,
    IReadOnlyList<FrontMatterEntry> Fields) : BlockNode(Range);

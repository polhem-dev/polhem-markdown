namespace Polhem.Markdown.Model;

/// <summary>
/// A field of <see cref="FrontMatterNode.Fields"/>: its key and its value, which is <see cref="Value"/>, text and at
/// most a link the safety policy allowed, or, for a nested value, <see cref="Code"/>, its source text shown as code.
/// </summary>
internal sealed record FrontMatterEntry(string Key, IReadOnlyList<InlineNode> Value, string? Code);

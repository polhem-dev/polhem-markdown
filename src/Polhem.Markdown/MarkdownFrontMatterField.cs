namespace Polhem.Markdown;

/// <summary>A field of a text's front matter: its key and its value.</summary>
public sealed class MarkdownFrontMatterField
{
    internal MarkdownFrontMatterField(string key, MarkdownFrontMatterValueKind kind, string text, IReadOnlyList<string> items)
    {
        Key = key;
        Kind = kind;
        Text = text;
        Items = items;
    }

    /// <summary>Gets the key, as written, without quotes.</summary>
    public string Key { get; }

    /// <summary>Gets what the value is.</summary>
    public MarkdownFrontMatterValueKind Kind { get; }

    /// <summary>
    /// Gets the value as text: a single value with its quotes and escapes resolved, the items of a list joined with
    /// <c>", "</c>, or the source text of a nested value. A value written as nothing is the empty string.
    /// </summary>
    /// <remarks>
    /// Values are not interpreted: a number, a date or a Boolean is the text it was written as, such as <c>2024-05-01</c>.
    /// </remarks>
    public string Text { get; }

    /// <summary>
    /// Gets the items of a list, each as text. A single value is a list of one item; a value written as nothing and a
    /// nested value have no items.
    /// </summary>
    public IReadOnlyList<string> Items { get; }
}

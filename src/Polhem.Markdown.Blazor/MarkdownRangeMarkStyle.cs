namespace Polhem.Markdown.Blazor;

/// <summary>How a <see cref="MarkdownRangeMark"/> is drawn over its range of the source.</summary>
public enum MarkdownRangeMarkStyle
{
    /// <summary>The range's background is filled with the mark's color.</summary>
    Background,

    /// <summary>A line in the mark's color runs under the range.</summary>
    Underline,

    /// <summary>A line in the mark's color runs through the middle of the range.</summary>
    Strikethrough,

    /// <summary>
    /// The range's text is drawn in the mark's color, in place of its syntax color. Where several of these marks cover the
    /// same text, the one added last wins.
    /// </summary>
    Foreground,
}

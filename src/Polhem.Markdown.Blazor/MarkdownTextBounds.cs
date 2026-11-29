namespace Polhem.Markdown.Blazor;

/// <summary>
/// Where a range of the text is on the screen, from <see cref="MarkdownEditor.GetTextBoundsAsync"/>: a box in CSS pixels,
/// measured from the top left corner of the editor's outer element.
/// </summary>
/// <param name="Left">How far the box's left edge is from the editor's.</param>
/// <param name="Top">How far the box's top edge is from the editor's.</param>
/// <param name="Width">How wide the box is: 0 for a single place.</param>
/// <param name="Height">How tall the box is.</param>
public readonly record struct MarkdownTextBounds(double Left, double Top, double Width, double Height);

using Avalonia.Media;
using AvaloniaEdit.Document;
using AvaloniaEdit.Rendering;

namespace Polhem.Markdown.Avalonia;

/// <summary>
/// Draws the emoji sequences of a <see cref="MarkdownEditor"/>'s lines in <see cref="EmojiText.FontFamily"/>, as the
/// viewer draws them, at <see cref="EmojiText.FontWeight"/> and keeping the style the syntax colours gave them. Only the font changes, not the text or
/// the caret positions; <c>EmojiSequenceTests.Editor_KeepsTextAndCaretPositions</c> checks both.
/// </summary>
internal sealed class EmojiColorizer : DocumentColorizingTransformer
{
    /// <inheritdoc/>
    protected override void ColorizeLine(DocumentLine line)
    {
        var text = CurrentContext.Document.GetText(line);
        foreach (var (start, length) in EmojiText.Find(text))
        {
            ChangeLinePart(line.Offset + start, line.Offset + start + length, element =>
            {
                var typeface = element.TextRunProperties.Typeface;
                element.TextRunProperties.SetTypeface(
                    new Typeface(EmojiText.FontFamily, typeface.Style, EmojiText.FontWeight, typeface.Stretch));
            });
        }
    }
}

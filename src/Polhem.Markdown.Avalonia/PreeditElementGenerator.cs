using AvaloniaEdit.Rendering;

namespace Polhem.Markdown.Avalonia;

/// <summary>Puts a <see cref="PreeditElement"/> at the caret while an input method composes.</summary>
internal sealed class PreeditElementGenerator : VisualLineElementGenerator
{
    /// <summary>Gets the offset in the document the composed text is drawn at.</summary>
    public int Offset { get; private set; }

    /// <summary>Gets the composed text, or an empty string when nothing is being composed.</summary>
    public string Text { get; private set; } = string.Empty;

    /// <summary>Sets the composed text and where it is drawn, and returns whether either changed.</summary>
    public bool Set(int offset, string text)
    {
        if (text == Text && (offset == Offset || text.Length == 0))
        {
            return false;
        }

        Offset = offset;
        Text = text;
        return true;
    }

    public override int GetFirstInterestedOffset(int startOffset) =>
        Text.Length > 0 && Offset >= startOffset ? Offset : -1;

    public override VisualLineElement ConstructElement(int offset) => new PreeditElement(Text);
}

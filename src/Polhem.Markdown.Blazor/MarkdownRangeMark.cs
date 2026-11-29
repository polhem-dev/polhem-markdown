namespace Polhem.Markdown.Blazor;

/// <summary>
/// A mark a host draws over a range of the source in <see cref="MarkdownEditor"/>, made by
/// <see cref="MarkdownEditor.AddMark"/>. Its range moves with the text as it is edited.
/// </summary>
public sealed class MarkdownRangeMark
{
    private readonly MarkdownEditor _editor;
    private int _removedStart;
    private int _removedLength;

    internal MarkdownRangeMark(
        MarkdownEditor editor, int id, int start, int end, MarkdownRangeMarkStyle style, string color, object? owner)
    {
        _editor = editor;
        Id = id;
        TextStart = start;
        TextEnd = end;
        Style = style;
        Color = color;
        Owner = owner;
    }

    /// <summary>Gets where the range starts now, as an offset in <see cref="MarkdownEditor.Markdown"/>.</summary>
    /// <remarks>Once the mark is removed, it keeps where the range was when it was removed.</remarks>
    public int Start => IsRemoved ? _removedStart : _editor.ToHostOffset(TextStart);

    /// <summary>Gets how many UTF-16 code units the range covers now.</summary>
    /// <remarks>Once the mark is removed, it keeps how long the range was when it was removed.</remarks>
    public int Length => IsRemoved ? _removedLength : _editor.ToHostOffset(TextEnd) - _editor.ToHostOffset(TextStart);

    /// <summary>Gets how the mark is drawn.</summary>
    public MarkdownRangeMarkStyle Style { get; }

    /// <summary>Gets the CSS color the mark is drawn with.</summary>
    public string Color { get; }

    /// <summary>Gets the key the host grouped the mark under, or <see langword="null"/> for none.</summary>
    public object? Owner { get; }

    /// <summary>
    /// Gets whether the mark is no longer in the editor: removed by the host, or gone with its text when the text was
    /// deleted or <see cref="MarkdownEditor.Markdown"/> was set.
    /// </summary>
    public bool IsRemoved { get; private set; }

    /// <summary>The number the script module knows the mark by.</summary>
    internal int Id { get; }

    /// <summary>Where the range starts in the textarea's text.</summary>
    internal int TextStart { get; private set; }

    /// <summary>Where the range ends in the textarea's text.</summary>
    internal int TextEnd { get; private set; }

    /// <summary>
    /// Moves the range with <paramref name="removed"/> characters at <paramref name="at"/> replaced by
    /// <paramref name="inserted"/> characters, as AvaloniaEdit moves the marks of the Avalonia editor.
    /// </summary>
    /// <remarks>
    /// Text inserted inside the range is part of it, and text inserted where it starts or ends is not; a replacement that
    /// begins in the range and runs past it cuts the range there. The script module moves its copy of the mark by the
    /// same rule, in <c>moveRange</c> of <c>polhem-markdown-editor.js</c>; both must agree.
    /// </remarks>
    internal void Move(int at, int removed, int inserted)
    {
        var delta = inserted - removed;
        if (removed == 0)
        {
            if (TextStart < at && at < TextEnd)
            {
                TextEnd += inserted;
            }
            else if (TextStart >= at)
            {
                TextStart += inserted;
                TextEnd += inserted;
            }
            return;
        }
        if (TextEnd < at)
        {
            return;
        }
        if (TextStart > at + removed)
        {
            TextStart += delta;
            TextEnd += delta;
        }
        else if (TextStart <= at)
        {
            TextEnd = TextEnd >= at + removed ? TextEnd + delta : at;
        }
        else
        {
            var rest = Math.Max(0, TextEnd - (at + removed));
            TextStart = at + inserted;
            TextEnd = TextStart + rest;
        }
    }

    /// <summary>Keeps the range as it is now, before the mark leaves the editor.</summary>
    internal void MarkRemoved()
    {
        if (IsRemoved)
        {
            return;
        }
        _removedStart = Start;
        _removedLength = Length;
        IsRemoved = true;
    }
}

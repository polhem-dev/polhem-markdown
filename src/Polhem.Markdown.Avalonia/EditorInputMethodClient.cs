using Avalonia;
using Avalonia.Input.TextInput;
using AvaloniaEdit.Editing;

namespace Polhem.Markdown.Avalonia;

/// <summary>
/// Tells the platform's input method what the editor holds around the caret: the caret's line, and the selection on it.
/// </summary>
/// <remarks>
/// It replaces the client AvaloniaEdit gives its text area, which reports the caret's column, counted from 1, as the
/// offset into the line, counted from 0. At the end of a line that offset is past the text, and an iOS input method that
/// composes, such as Zhuyin, reads the range and closes the app (polhem-dev/polhem-markdown#201).
/// </remarks>
internal sealed class EditorInputMethodClient : TextInputMethodClient
{
    private readonly TextArea _textArea;

    public EditorInputMethodClient(TextArea textArea)
    {
        _textArea = textArea;
        _textArea.Caret.PositionChanged += (_, _) => OnCaretOrSelectionChanged();
        _textArea.SelectionChanged += (_, _) => OnCaretOrSelectionChanged();

        // NOTE: a key such as Delete changes the line without moving the caret. MarkdownEditor keeps one document for
        // its whole life, so the client listens to that one.
        _textArea.Document.TextChanged += (_, _) => RaiseSurroundingTextChanged();
    }

    public override Visual TextViewVisual => _textArea;

    public override bool SupportsPreedit => false;

    public override bool SupportsSurroundingText => true;

    public override Rect CursorRectangle
    {
        get
        {
            var transform = _textArea.TextView.TransformToVisual(_textArea);
            if (transform is null)
            {
                return default;
            }

            var rect = _textArea.Caret.CalculateCaretRectangle().TransformToAABB(transform.Value);
            var scrollOffset = _textArea.TextView.ScrollOffset;
            return rect.WithX(rect.X - scrollOffset.X).WithY(rect.Y - scrollOffset.Y);
        }
    }

    public override string SurroundingText
    {
        get
        {
            var line = CaretLine();
            return line is null ? string.Empty : _textArea.Document.GetText(line.Offset, line.Length);
        }
    }

    /// <summary>
    /// Gets or sets the selection as offsets into <see cref="SurroundingText"/>. A selection that reaches past the
    /// caret's line is cut at the line's ends.
    /// </summary>
    public override TextSelection Selection
    {
        get
        {
            var line = CaretLine();
            if (line is null)
            {
                return new TextSelection(0, 0);
            }

            var caret = ToLine(line, _textArea.Caret.Offset);
            if (_textArea.Selection.IsEmpty)
            {
                return new TextSelection(caret, caret);
            }

            var segment = _textArea.Selection.SurroundingSegment;
            return new TextSelection(ToLine(line, segment.Offset), ToLine(line, segment.EndOffset));
        }
        set
        {
            var line = CaretLine();
            if (line is null)
            {
                return;
            }

            var start = line.Offset + Math.Clamp(Math.Min(value.Start, value.End), 0, line.Length);
            var end = line.Offset + Math.Clamp(Math.Max(value.Start, value.End), 0, line.Length);
            _textArea.Selection = AvaloniaEdit.Editing.Selection.Create(_textArea, start, end);
            _textArea.Caret.Offset = end;
        }
    }

    public override void SetPreeditText(string? preeditText)
    {
        // Composed text is shown by the input method's own window until it is committed; preedit is the second part of
        // polhem-dev/polhem-markdown#201.
    }

    private AvaloniaEdit.Document.DocumentLine? CaretLine() =>
        _textArea.Document is { } document ? document.GetLineByOffset(_textArea.Caret.Offset) : null;

    private static int ToLine(AvaloniaEdit.Document.DocumentLine line, int offset) =>
        Math.Clamp(offset - line.Offset, 0, line.Length);

    private void OnCaretOrSelectionChanged()
    {
        RaiseCursorRectangleChanged();
        RaiseSurroundingTextChanged();
        RaiseSelectionChanged();
    }
}

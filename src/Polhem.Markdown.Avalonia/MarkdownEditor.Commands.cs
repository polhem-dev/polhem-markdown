using Avalonia;
using Avalonia.Input;
using AvaloniaEdit.Editing;
using Polhem.Markdown.Editing;

namespace Polhem.Markdown.Avalonia;

// Formats, their shortcuts, and the list keys: Enter continues a list, Tab and Shift+Tab move an item in and out. A
// Markdown marker typed over the selection wraps it. Also the keys to the start and the end of the document, which
// AvaloniaEdit misses on macOS.
public partial class MarkdownEditor
{
    /// <summary>
    /// The character the last key pressed types, until text arrives, to tell a marker typed with a key from one an input
    /// method composed.
    /// </summary>
    private string? _keySymbol;

    /// <summary>
    /// Applies <paramref name="format"/> to the selection, or removes it when the selection already has it, as one step
    /// to undo. Nothing happens when the editor is read-only.
    /// </summary>
    /// <remarks>
    /// An inline format such as <see cref="MarkdownFormat.Bold"/> wraps the selection in its markers, or, with nothing
    /// selected, inserts a pair with the caret between. A line format such as <see cref="MarkdownFormat.BulletList"/>
    /// applies to every line the selection touches. <see cref="MarkdownFormat.Table"/> and
    /// <see cref="MarkdownFormat.HorizontalRule"/> insert a block below the selection instead, and are never removed. The
    /// command shortcut with B, I, K and E applies
    /// <see cref="MarkdownFormat.Bold"/>, <see cref="MarkdownFormat.Italic"/>, <see cref="MarkdownFormat.Link"/> and
    /// <see cref="MarkdownFormat.InlineCode"/>: Ctrl, or Cmd on macOS.
    /// </remarks>
    public void ApplyFormat(MarkdownFormat format)
    {
        if (!IsReadOnly)
        {
            Apply(MarkdownFormatter.Apply(_editor.Text, _editor.SelectionStart, _editor.SelectionLength, format));
        }
    }

    /// <summary>
    /// Makes the lines the selection touches headings one level deeper than the first of them is, as one step to undo:
    /// plain text becomes a level 1 heading, then level 2, then level 3, and a heading of level 3 or deeper becomes plain
    /// text again. Nothing happens when the editor is read-only.
    /// </summary>
    /// <remarks>Lines without text are left as they are.</remarks>
    public void CycleHeading()
    {
        if (!IsReadOnly)
        {
            Apply(MarkdownFormatter.CycleHeading(_editor.Text, _editor.SelectionStart, _editor.SelectionLength));
        }
    }

    private static MarkdownFormat? Shortcut(Key key) => key switch
    {
        Key.B => MarkdownFormat.Bold,
        Key.I => MarkdownFormat.Italic,
        Key.K => MarkdownFormat.Link,
        Key.E => MarkdownFormat.InlineCode,
        _ => null,
    };

    /// <summary>Handles the keys before the editor inside does, so a list item continues instead of a plain new line.</summary>
    private void OnTextAreaKeyDown(object? sender, KeyEventArgs e)
    {
        _keySymbol = e.Key == Key.ImeProcessed ? null : e.KeySymbol;
        if (DocumentKey(e.Key, e.KeyModifiers, CommandModifiers()) is var (toEnd, extend))
        {
            MoveToDocumentEdge(toEnd, extend);
            e.Handled = true;
            return;
        }
        if (IsReadOnly)
        {
            return;
        }
        var edit = e switch
        {
            _ when e.KeyModifiers == CommandModifiers() && Shortcut(e.Key) is { } format =>
                MarkdownFormatter.Apply(_editor.Text, _editor.SelectionStart, _editor.SelectionLength, format),
            { Key: Key.Enter, KeyModifiers: KeyModifiers.None } when _editor.SelectionLength == 0 =>
                MarkdownFormatter.ContinueList(_editor.Text, _editor.CaretOffset),
            { Key: Key.Tab, KeyModifiers: KeyModifiers.None or KeyModifiers.Shift } =>
                MarkdownFormatter.IndentListItem(_editor.Text, _editor.SelectionStart, _editor.SelectionLength, e.KeyModifiers == KeyModifiers.Shift),
            _ => null,
        };
        if (edit is { } change)
        {
            Apply(change);
            e.Handled = true;
        }
    }

    /// <summary>
    /// Wraps the selection in a Markdown marker typed over it, such as <c>*</c>, instead of replacing it, as one step to
    /// undo.
    /// </summary>
    /// <remarks>
    /// Only a character the key just pressed types counts. Text an input method composed arrives after the key that ends
    /// the composition, whose character is a different one, so it is typed as usual. So is a marker over the proposed
    /// text of a pending preview, which the read-only sections then refuse as they refuse any typing there.
    /// </remarks>
    private void OnTextAreaTextInput(object? sender, TextInputEventArgs e)
    {
        var typedByKey = e.Text is { Length: > 0 } typed && typed == _keySymbol;
        _keySymbol = null;
        var start = _editor.SelectionStart;
        var length = _editor.SelectionLength;
        if (!typedByKey || IsReadOnly || length == 0 || _editor.TextArea.Selection is RectangleSelection
            || (PendingPreviewSpan is { } span && span.Touches(start, length)))
        {
            return;
        }
        if (MarkdownFormatter.WrapSelection(_editor.Text, start, length, e.Text!) is { } edit)
        {
            Apply(edit);
            e.Handled = true;
        }
    }

    /// <summary>
    /// Whether a key moves the caret to the start or the end of the document, and whether it extends the selection there:
    /// Cmd+Up and Cmd+Down on macOS, whose command modifier is <paramref name="command"/>, and Ctrl+Home and Ctrl+End
    /// elsewhere, with Shift to extend.
    /// </summary>
    /// <remarks>AvaloniaEdit does not take these keys on macOS, where Cmd is not Ctrl.</remarks>
    internal static (bool ToEnd, bool Extend)? DocumentKey(Key key, KeyModifiers modifiers, KeyModifiers command)
    {
        if ((modifiers & ~KeyModifiers.Shift) != command)
        {
            return null;
        }
        var extend = modifiers.HasFlag(KeyModifiers.Shift);
        var mac = command == KeyModifiers.Meta;
        return key switch
        {
            Key.Up when mac => (false, extend),
            Key.Down when mac => (true, extend),
            Key.Home when !mac => (false, extend),
            Key.End when !mac => (true, extend),
            _ => null,
        };
    }

    /// <summary>
    /// Moves the caret to the start or the end of the document and scrolls it into view; with <paramref name="extend"/>,
    /// the selection runs from where it was anchored to there.
    /// </summary>
    private void MoveToDocumentEdge(bool toEnd, bool extend) => RunBatch(() =>
    {
        var textArea = _editor.TextArea;
        var target = toEnd ? _editor.Document.TextLength : 0;
        if (extend)
        {
            // The anchor is the end of the selection the caret is not at. With nothing selected the selection starts at the
            // caret and is empty, so the anchor is the caret.
            var anchor = _editor.CaretOffset == _editor.SelectionStart
                ? _editor.SelectionStart + _editor.SelectionLength
                : _editor.SelectionStart;
            textArea.Selection = Selection.Create(textArea, anchor, target);
        }
        else
        {
            textArea.ClearSelection();
        }
        textArea.Caret.Offset = target;
        textArea.Caret.BringCaretToView();
    });

    /// <summary>The platform's command modifier: Cmd on macOS, Ctrl elsewhere.</summary>
    private static KeyModifiers CommandModifiers() =>
        Application.Current?.PlatformSettings?.HotkeyConfiguration.CommandModifiers ?? KeyModifiers.Control;

    /// <summary>Makes <paramref name="edit"/> as one change, so one undo takes it back, and shows its selection.</summary>
    private void Apply(MarkdownEdit edit) => RunBatch(() =>
    {
        _editor.Document.Replace(edit.Start, edit.Length, edit.Text);
        _editor.Select(edit.SelectionStart, edit.SelectionLength);
        _editor.TextArea.Caret.BringCaretToView();
    });
}

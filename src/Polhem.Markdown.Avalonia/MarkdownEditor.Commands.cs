using Avalonia;
using Avalonia.Input;
using AvaloniaEdit.Editing;
using Polhem.Markdown.Editing;

namespace Polhem.Markdown.Avalonia;

// Formats, their shortcuts, and the list and table keys: Enter continues a list, Tab and Shift+Tab move an item in and
// out, or move between the cells of a table and align it. A Markdown marker typed over the selection wraps it. Also the
// keys to the start and the end of the document, which AvaloniaEdit misses on macOS.
public partial class MarkdownEditor
{
    /// <summary>
    /// How many keys that may type were pressed since text last arrived or the selection last moved, to tell a marker
    /// typed with one key from text an input method composed.
    /// </summary>
    private int _keysSinceText;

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

    /// <summary>
    /// Aligns the pipe table the caret is in, as one step to undo: every row gets a bar at each end and its cells are
    /// padded so the bars line up, and the delimiter row is drawn again to the columns' widths, keeping each column's
    /// alignment colons. Nothing happens when the caret is not in a table or the editor is read-only.
    /// </summary>
    /// <remarks>
    /// Width counts a wide character, such as a Chinese one, as two columns, so the table lines up in a monospaced font.
    /// The selection keeps to the text it was in. Tab and Shift+Tab in a table move to the next and the previous cell and
    /// align the table too; Tab in the last cell adds a row.
    /// </remarks>
    public void FormatTable()
    {
        if (!IsReadOnly && MarkdownFormatter.FormatTable(_editor.Text, _editor.SelectionStart, _editor.SelectionLength) is { } edit)
        {
            Apply(edit);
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

    /// <summary>
    /// Handles the keys before the editor inside does, so a list item continues instead of a plain new line, and Tab in a
    /// table moves to the next cell instead of typing a tab.
    /// </summary>
    private void OnTextAreaKeyDown(object? sender, KeyEventArgs e)
    {
        if (!IsModifier(e) && !IsCommandKey(e.KeyModifiers))
        {
            _keysSinceText++;
        }
        if (DocumentKey(e.Key, e.KeyModifiers, CommandModifiers()) is var (toEnd, extend))
        {
            MoveToDocumentEdge(toEnd, extend);
            e.Handled = true;
            return;
        }
        if (ExpandSelectionKey(e.Key, e.KeyModifiers, CommandModifiers()) is { } expand)
        {
            if (expand)
            {
                ExpandSelection();
            }
            else
            {
                ShrinkSelection();
            }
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
                MarkdownFormatter.IndentListItem(_editor.Text, _editor.SelectionStart, _editor.SelectionLength, e.KeyModifiers == KeyModifiers.Shift)
                ?? MarkdownFormatter.MoveTableCell(_editor.Text, _editor.SelectionStart, _editor.SelectionLength, e.KeyModifiers == KeyModifiers.Shift),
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
    /// <para>
    /// Only text that one key typed counts: the only key, but for modifiers and command shortcuts, pressed since text last
    /// arrived or the selection last moved. An input method takes several keys before it hands over what it composed, and
    /// text that arrives with no key at all, such as from dictation, is typed as usual too.
    /// </para>
    /// <para>
    /// NOTE: the key itself cannot tell. On macOS every key that goes through the input source arrives as
    /// <see cref="Key.ImeProcessed"/>, and <see cref="KeyEventArgs.KeySymbol"/> is the character without Shift, <c>8</c>
    /// for <c>*</c>.
    /// </para>
    /// <para>
    /// A marker over the proposed text of a pending preview is typed as usual, which the read-only sections then refuse as
    /// they refuse any typing there.
    /// </para>
    /// </remarks>
    private void OnTextAreaTextInput(object? sender, TextInputEventArgs e)
    {
        var typedByKey = _keysSinceText == 1;
        _keysSinceText = 0;
        var start = _editor.SelectionStart;
        var length = _editor.SelectionLength;
        if (e.Handled || !typedByKey || IsReadOnly || length == 0 || _editor.TextArea.Selection is RectangleSelection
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

    /// <summary>Whether a key is Shift, Ctrl, Alt, Cmd or Caps Lock, which type nothing themselves.</summary>
    private static bool IsModifier(KeyEventArgs e) =>
        e.Key is Key.LeftShift or Key.RightShift or Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
            or Key.LWin or Key.RWin or Key.CapsLock
        || e.PhysicalKey is PhysicalKey.ShiftLeft or PhysicalKey.ShiftRight or PhysicalKey.ControlLeft
            or PhysicalKey.ControlRight or PhysicalKey.AltLeft or PhysicalKey.AltRight or PhysicalKey.MetaLeft
            or PhysicalKey.MetaRight or PhysicalKey.CapsLock;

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

    /// <summary>
    /// Makes <paramref name="edit"/> as one change, so one undo takes it back, and shows its selection. An edit that
    /// changes no text, such as Tab in a table already aligned, only selects, and leaves nothing to undo.
    /// </summary>
    private void Apply(MarkdownEdit edit) => RunBatch(() =>
    {
        if (edit.Length > 0 || edit.Text.Length > 0)
        {
            _editor.Document.Replace(edit.Start, edit.Length, edit.Text);
        }
        _editor.Select(edit.SelectionStart, edit.SelectionLength);
        _editor.TextArea.Caret.BringCaretToView();
    });
}

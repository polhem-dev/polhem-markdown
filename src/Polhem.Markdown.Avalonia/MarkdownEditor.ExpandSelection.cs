using Avalonia.Input;
using Polhem.Markdown.Editing;

namespace Polhem.Markdown.Avalonia;

// Expanding and shrinking the selection along the structure of the text, as Expand Selection and Shrink Selection do
// in code editors (#229).
public partial class MarkdownEditor
{
    /// <summary>The selections that expanding left behind, the latest on top, for shrinking to go back to.</summary>
    private readonly Stack<(int Start, int Length)> _selectionsBeforeExpand = new();

    /// <summary>The selection that expanding or shrinking last made, to tell whether the user has changed it since.</summary>
    private (int Start, int Length)? _expandedSelection;

    /// <summary>
    /// Grows the selection to the next larger part of the text that contains it: the word, the sentence, each block around
    /// it, each section, and the whole text.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A block is a paragraph with all its lines, a list item, a whole list, a block quote, a code block (first its code,
    /// then the block with its fences), a table row or a whole table. A section is a heading with what follows it up to the
    /// next heading of the same or a higher level. A part the same as the selection is passed over, and nothing happens when
    /// the whole text is selected.
    /// </para>
    /// <para>
    /// The keys are Shift+Alt+Right, and Ctrl+Shift+Cmd+Right where the command modifier is Cmd, as on macOS. It works when
    /// the editor is read-only too.
    /// </para>
    /// </remarks>
    public void ExpandSelection()
    {
        var current = (_editor.SelectionStart, _editor.SelectionLength);
        if (_expandedSelection != current)
        {
            _selectionsBeforeExpand.Clear();
        }
        if (SelectionScopes.Expand(_editor.Text, current.Item1, current.Item2) is { } next)
        {
            _selectionsBeforeExpand.Push(current);
            Select(next.Start, next.Length);
            _expandedSelection = next;
        }
    }

    /// <summary>
    /// Takes the selection back to what it was before the last <see cref="ExpandSelection"/>, in the order expanding went.
    /// </summary>
    /// <remarks>
    /// Nothing happens when the selection has not been expanded, or has changed since in another way, such as by the
    /// mouse or by typing. The keys are Shift+Alt+Left, and Ctrl+Shift+Cmd+Left where the command modifier is Cmd, as on
    /// macOS.
    /// </remarks>
    public void ShrinkSelection()
    {
        var current = (_editor.SelectionStart, _editor.SelectionLength);
        if (_expandedSelection != current || !_selectionsBeforeExpand.TryPop(out var previous))
        {
            return;
        }
        Select(previous.Start, previous.Length);
        _expandedSelection = previous;
    }

    /// <summary>
    /// Whether a key expands the selection (<see langword="true"/>) or shrinks it (<see langword="false"/>), where
    /// <paramref name="command"/> is the platform's command modifier, or <see langword="null"/> for any other key.
    /// </summary>
    /// <remarks>
    /// The keys are VS Code's: Ctrl+Shift+Cmd with an arrow on macOS, where Shift+Option with an arrow selects by word,
    /// and Shift+Alt with an arrow elsewhere.
    /// </remarks>
    internal static bool? ExpandSelectionKey(Key key, KeyModifiers modifiers, KeyModifiers command)
    {
        var chord = command == KeyModifiers.Meta
            ? KeyModifiers.Control | KeyModifiers.Shift | KeyModifiers.Meta
            : KeyModifiers.Shift | KeyModifiers.Alt;
        if (modifiers != chord)
        {
            return null;
        }
        return key switch
        {
            Key.Right => true,
            Key.Left => false,
            _ => null,
        };
    }
}

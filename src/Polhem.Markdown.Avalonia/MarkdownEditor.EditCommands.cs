using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using AvaloniaEdit.Document;

namespace Polhem.Markdown.Avalonia;

// The commands of an Edit menu, for a host that builds one, and the keys of those AvaloniaEdit misses on macOS.
public partial class MarkdownEditor
{
    /// <summary>
    /// Whether the last key pressed held Cmd or Ctrl and the editor did not take it, so the text it would type is dropped.
    /// </summary>
    private bool _dropTextOfKey;

    /// <summary>Removes the selection and puts it on the clipboard, as one step to undo.</summary>
    /// <remarks>
    /// With nothing selected it takes the caret's whole line, as its key does. It does nothing when the editor is read-only.
    /// </remarks>
    public void Cut() => _editor.Cut();

    /// <summary>Puts the selection on the clipboard.</summary>
    /// <remarks>With nothing selected it copies the caret's whole line, as its key does.</remarks>
    public void Copy() => _editor.Copy();

    /// <summary>Replaces the selection with the text on the clipboard, as one step to undo, and scrolls to the caret.</summary>
    /// <remarks>
    /// It does nothing when the editor is read-only, the clipboard holds no text, or the selection is in the proposed text
    /// of a pending preview. Line breaks take the form of those of the line the caret is on.
    /// </remarks>
    /// <returns>A task that completes when the text has been pasted, or nothing will be.</returns>
    public async Task PasteAsync()
    {
        if (IsReadOnly || TopLevel.GetTopLevel(this)?.Clipboard is not { } clipboard)
        {
            return;
        }
        var text = await clipboard.TryGetTextAsync();
        if (string.IsNullOrEmpty(text) || IsReadOnly)
        {
            return;
        }
        var textArea = _editor.TextArea;
        var newLine = TextUtilities.GetNewLineFromDocument(_editor.Document, textArea.Caret.Line);
        RunBatch(() =>
        {
            // NOTE: the selection keeps the user out of the proposed text of a pending preview, as typing does.
            textArea.Selection.ReplaceSelectionWithText(TextUtilities.NormalizeNewLines(text, newLine));
            textArea.Caret.BringCaretToView();
        });
    }

    /// <summary>Selects the whole text.</summary>
    public void SelectAll() => _editor.SelectAll();

    /// <summary>
    /// Whether a key redoes: Cmd+Shift+Z on macOS, whose command modifier is <paramref name="command"/>, and Ctrl+Y and
    /// Ctrl+Shift+Z elsewhere.
    /// </summary>
    internal static bool IsRedoKey(Key key, KeyModifiers modifiers, KeyModifiers command) =>
        (key == Key.Z && modifiers == (command | KeyModifiers.Shift))
        || (command != KeyModifiers.Meta && key == Key.Y && modifiers == command);

    /// <summary>
    /// Whether a key held Cmd or Ctrl, so the text it would type is not meant as text. Ctrl with Alt is AltGr on Windows,
    /// which types characters such as @ and € on many keyboards, so that is kept.
    /// </summary>
    internal static bool IsCommandKey(KeyModifiers modifiers) =>
        modifiers.HasFlag(KeyModifiers.Meta)
        || (modifiers.HasFlag(KeyModifiers.Control) && !modifiers.HasFlag(KeyModifiers.Alt));

    /// <summary>Redoes on the platform's redo keys, which AvaloniaEdit misses on macOS.</summary>
    private void OnEditKeyDown(object? sender, KeyEventArgs e)
    {
        _dropTextOfKey = false;
        if (IsRedoKey(e.Key, e.KeyModifiers, CommandModifiers()))
        {
            Redo();
            e.Handled = true;
        }
    }

    /// <summary>
    /// Notes a key with Cmd or Ctrl that nothing took, once it has been through the editor and AvaloniaEdit, so its text
    /// does not reach the document.
    /// </summary>
    private void OnEditKeyDownUnhandled(object? sender, KeyEventArgs e) => _dropTextOfKey = IsCommandKey(e.KeyModifiers);

    private void OnEditTextInput(object? sender, TextInputEventArgs e)
    {
        if (_dropTextOfKey)
        {
            _dropTextOfKey = false;
            e.Handled = true;
        }
    }

    /// <summary>Takes the keys and the text input of the text area for the commands above.</summary>
    private void AddEditCommandHandlers()
    {
        var textArea = _editor.TextArea;
        textArea.AddHandler(KeyDownEvent, OnEditKeyDown, RoutingStrategies.Tunnel);
        textArea.AddHandler(KeyDownEvent, OnEditKeyDownUnhandled, RoutingStrategies.Bubble, handledEventsToo: false);
        textArea.AddHandler(TextInputEvent, OnEditTextInput, RoutingStrategies.Tunnel);
    }
}

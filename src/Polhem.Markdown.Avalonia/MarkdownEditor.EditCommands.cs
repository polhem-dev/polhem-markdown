using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using AvaloniaEdit.Document;
using AvaloniaEdit.Editing;
using Polhem.Markdown.Editing;

namespace Polhem.Markdown.Avalonia;

// The commands of an Edit menu, for a host that builds one, and the keys of those AvaloniaEdit misses on macOS or in a
// browser on a Mac. An address pasted over a selection makes it a link.
public partial class MarkdownEditor
{
    /// <summary>
    /// Whether the last key pressed held Cmd or Ctrl and the editor did not take it, so the text it would type is dropped.
    /// </summary>
    private bool _dropTextOfKey;

    /// <summary>
    /// The command modifier of AvaloniaEdit's own keys. AvaloniaEdit picks it from the operating system rather than from the
    /// platform's key settings, so in a browser on a Mac it is Ctrl while the platform's is Cmd.
    /// </summary>
    internal static KeyModifiers TextEditorCommandModifiers { get; } =
        AvaloniaEdit.ApplicationCommands.SelectAll.Gesture.KeyModifiers;

    /// <summary>The paste the paste key started over a selection, for the tests to wait for.</summary>
    private Task _keyPaste = Task.CompletedTask;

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
    /// <para>
    /// It does nothing when the editor is read-only, the clipboard holds no text, or the selection is in the proposed text
    /// of a pending preview. Line breaks take the form of those of the line the caret is on.
    /// </para>
    /// <para>
    /// When the clipboard holds one address, such as <c>https://example.com</c>, and the selection is text on one line,
    /// the selection becomes a link to it instead, <c>[text](https://example.com)</c>, as the paste key does. The address
    /// must use a scheme the viewer opens by default.
    /// </para>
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
        if (LinkPaste(text) is { } link)
        {
            Apply(link);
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

    /// <summary>The paste the paste key started, for the tests to wait for.</summary>
    internal Task KeyPaste => _keyPaste;

    /// <summary>
    /// Redoes on the platform's redo keys, which AvaloniaEdit misses on macOS, takes the paste key over a selection, so an
    /// address pasted there makes a link, and takes the platform's text keys where AvaloniaEdit's take another modifier.
    /// </summary>
    private void OnEditKeyDown(object? sender, KeyEventArgs e)
    {
        _dropTextOfKey = false;
        if (IsRedoKey(e.Key, e.KeyModifiers, CommandModifiers()))
        {
            Redo();
            e.Handled = true;
        }
        else if (!IsReadOnly && _editor.SelectionLength > 0 && IsPasteKey(e))
        {
            e.Handled = true;
            _keyPaste = PasteOverSelectionAsync();
        }
        else if (PlatformTextCommand(e) is { } command)
        {
            command();
            e.Handled = true;
            _dropTextOfKey = IsCommandKey(e.KeyModifiers);
        }
    }

    /// <summary>
    /// The command of one of the platform's keys to select all, undo, copy, cut or paste, when AvaloniaEdit's own keys take
    /// another command modifier and so miss it; otherwise <see langword="null"/>, and AvaloniaEdit takes the key.
    /// </summary>
    /// <remarks>
    /// Each command runs AvaloniaEdit's own command for the key, as its key would. Where the modifiers agree, as on macOS
    /// itself, nothing is taken here and AvaloniaEdit's keys run the commands.
    /// </remarks>
    private Action? PlatformTextCommand(KeyEventArgs e)
    {
        if (Application.Current?.PlatformSettings?.HotkeyConfiguration is not { } keys
            || keys.CommandModifiers == TextEditorCommandModifiers)
        {
            return null;
        }
        if (Matches(keys.SelectAll))
        {
            return _editor.SelectAll;
        }
        if (Matches(keys.Undo))
        {
            return () => _editor.Undo();
        }
        if (Matches(keys.Copy))
        {
            return _editor.Copy;
        }
        if (Matches(keys.Cut))
        {
            return _editor.Cut;
        }
        return Matches(keys.Paste) ? _editor.Paste : null;

        bool Matches(List<KeyGesture> gestures) => gestures.Any(gesture => gesture.Matches(e));
    }

    /// <summary>Whether a key is one of the platform's paste keys: Cmd+V on macOS, Ctrl+V and Shift+Insert elsewhere.</summary>
    private static bool IsPasteKey(KeyEventArgs e) =>
        Application.Current?.PlatformSettings?.HotkeyConfiguration.Paste is { } gestures
            ? gestures.Any(gesture => gesture.Matches(e))
            : e.Key == Key.V && e.KeyModifiers == KeyModifiers.Control;

    /// <summary>
    /// Makes the selection a link to the address on the clipboard, or, when the clipboard holds anything else, pastes as
    /// AvaloniaEdit does, which keeps its own ways, such as pasting a copied line above the caret's.
    /// </summary>
    private async Task PasteOverSelectionAsync()
    {
        var text = TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard ? await clipboard.TryGetTextAsync() : null;
        if (IsReadOnly)
        {
            return;
        }
        if (text is not null && LinkPaste(text) is { } link)
        {
            Apply(link);
        }
        else
        {
            _editor.Paste();
        }
    }

    /// <summary>
    /// The edit that makes the selection a link to <paramref name="pasted"/>, when that is one address and the selection is
    /// text on one line outside the proposed text of a pending preview; otherwise <see langword="null"/>.
    /// </summary>
    private MarkdownEdit? LinkPaste(string pasted)
    {
        var start = _editor.SelectionStart;
        var length = _editor.SelectionLength;
        if (length == 0 || _editor.TextArea.Selection is RectangleSelection
            || (PendingPreviewSpan is { } span && span.Touches(start, length)))
        {
            return null;
        }
        return MarkdownFormatter.PasteLink(_editor.Text, start, length, pasted);
    }

    /// <summary>
    /// Notes a key with Cmd or Ctrl that nothing took, once it has been through the editor and AvaloniaEdit, so its text
    /// does not reach the document. Cmd or Ctrl pressed alone types nothing, so the text that follows it, such as an emoji
    /// from the macOS picker that Ctrl+Cmd+Space opens, is kept (#226).
    /// </summary>
    private void OnEditKeyDownUnhandled(object? sender, KeyEventArgs e) =>
        _dropTextOfKey = IsCommandKey(e.KeyModifiers) && !IsModifier(e);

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

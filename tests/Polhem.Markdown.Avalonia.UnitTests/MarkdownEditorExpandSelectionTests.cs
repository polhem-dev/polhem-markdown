using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;

namespace Polhem.Markdown.Avalonia.UnitTests;

[Collection(HeadlessCollection.Name)]
public class MarkdownEditorExpandSelectionTests(HeadlessSession session)
{
    private const string Text = "## Install\n\nIt works off‸line,\nwith your model. Really.\n";

    private static MarkdownEditor Show(string marked)
    {
        var caret = marked.IndexOf('‸', StringComparison.Ordinal);
        var editor = new MarkdownEditor { Markdown = marked.Remove(caret, 1) };
        var window = new Window { Width = 600, Height = 400, Content = editor };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        editor.TextEditor.TextArea.Focus();
        editor.CaretOffset = caret;
        return editor;
    }

    private static void Press(MarkdownEditor editor, Key key, KeyModifiers modifiers) =>
        editor.TextEditor.TextArea.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key, KeyModifiers = modifiers });

    private static KeyModifiers Chord =>
        Application.Current?.PlatformSettings?.HotkeyConfiguration.CommandModifiers == KeyModifiers.Meta
            ? KeyModifiers.Control | KeyModifiers.Shift | KeyModifiers.Meta
            : KeyModifiers.Shift | KeyModifiers.Alt;

    [Fact(DisplayName = "Expanding grows the selection a level at a time, and shrinking goes back the same way to the caret")]
    public Task ExpandThenShrink() => session.RunAsync(() =>
    {
        var editor = Show(Text);

        var expanded = new List<string>();
        for (var i = 0; i < 4; i++)
        {
            editor.ExpandSelection();
            expanded.Add(editor.SelectedText);
        }
        Assert.Equal(
            ["offline", "It works offline,\nwith your model.", "It works offline,\nwith your model. Really.", "## Install\n\nIt works offline,\nwith your model. Really."],
            expanded);

        var shrunk = new List<string>();
        for (var i = 0; i < 3; i++)
        {
            editor.ShrinkSelection();
            shrunk.Add(editor.SelectedText);
        }
        Assert.Equal(["It works offline,\nwith your model. Really.", "It works offline,\nwith your model.", "offline"], shrunk);
        editor.ShrinkSelection();
        Assert.Equal(0, editor.SelectionLength);
        Assert.Equal(Text.IndexOf('‸', StringComparison.Ordinal), editor.CaretOffset);
    });

    [Fact(DisplayName = "Shrinking does nothing once the selection has changed in another way")]
    public Task ShrinkAfterOtherChange() => session.RunAsync(() =>
    {
        var editor = Show(Text);
        editor.ExpandSelection();
        editor.ExpandSelection();

        editor.Select(12, 2);
        editor.ShrinkSelection();

        Assert.Equal((12, 2), (editor.SelectionStart, editor.SelectionLength));
    });

    [Fact(DisplayName = "The platform's keys expand and shrink the selection, read-only too")]
    public Task Keys() => session.RunAsync(() =>
    {
        var editor = Show(Text);
        editor.IsReadOnly = true;

        Press(editor, Key.Right, Chord);
        Assert.Equal("offline", editor.SelectedText);
        Press(editor, Key.Right, Chord);
        Assert.Equal("It works offline,\nwith your model.", editor.SelectedText);
        Press(editor, Key.Left, Chord);

        Assert.Equal("offline", editor.SelectedText);
        Assert.Equal(Text.Replace("‸", "", StringComparison.Ordinal), editor.Markdown);
    });

    [Theory(DisplayName = "Ctrl+Shift+Cmd with an arrow on macOS, and Shift+Alt with an arrow elsewhere, expand and shrink")]
    [InlineData(Key.Right, KeyModifiers.Control | KeyModifiers.Shift | KeyModifiers.Meta, KeyModifiers.Meta, true)]
    [InlineData(Key.Left, KeyModifiers.Control | KeyModifiers.Shift | KeyModifiers.Meta, KeyModifiers.Meta, false)]
    [InlineData(Key.Right, KeyModifiers.Shift | KeyModifiers.Alt, KeyModifiers.Control, true)]
    [InlineData(Key.Left, KeyModifiers.Shift | KeyModifiers.Alt, KeyModifiers.Control, false)]
    public void ExpandSelectionKey_PlatformKeys(Key key, KeyModifiers modifiers, KeyModifiers command, bool expand) =>
        Assert.Equal(expand, MarkdownEditor.ExpandSelectionKey(key, modifiers, command));

    [Theory(DisplayName = "Other keys are left alone: Shift+Option with an arrow on macOS selects by word, and Shift+Alt+Up elsewhere")]
    [InlineData(Key.Right, KeyModifiers.Shift | KeyModifiers.Alt, KeyModifiers.Meta)]
    [InlineData(Key.Up, KeyModifiers.Shift | KeyModifiers.Alt, KeyModifiers.Control)]
    [InlineData(Key.Right, KeyModifiers.Control | KeyModifiers.Shift | KeyModifiers.Meta, KeyModifiers.Control)]
    public void ExpandSelectionKey_OtherKeys_Null(Key key, KeyModifiers modifiers, KeyModifiers command) =>
        Assert.Null(MarkdownEditor.ExpandSelectionKey(key, modifiers, command));
}

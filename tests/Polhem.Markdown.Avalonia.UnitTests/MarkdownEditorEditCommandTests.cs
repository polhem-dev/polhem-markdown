using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;

namespace Polhem.Markdown.Avalonia.UnitTests;

[Collection(HeadlessCollection.Name)]
public class MarkdownEditorEditCommandTests(HeadlessSession session)
{
    private static MarkdownEditor Show(string markdown)
    {
        var editor = new MarkdownEditor { Markdown = markdown };
        var window = new Window { Width = 600, Height = 400, Content = editor };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return editor;
    }

    private static KeyModifiers Command =>
        Application.Current?.PlatformSettings?.HotkeyConfiguration.CommandModifiers ?? KeyModifiers.Control;

    private static void Press(MarkdownEditor editor, Key key, KeyModifiers modifiers = KeyModifiers.None) =>
        editor.TextEditor.TextArea.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key, KeyModifiers = modifiers });

    private static void TypeText(MarkdownEditor editor, string text) =>
        editor.TextEditor.TextArea.RaiseEvent(new TextInputEventArgs { RoutedEvent = InputElement.TextInputEvent, Text = text });

    [Theory(DisplayName = "Cmd+Shift+Z redoes on macOS, and Ctrl+Y and Ctrl+Shift+Z elsewhere")]
    [InlineData(Key.Z, KeyModifiers.Meta | KeyModifiers.Shift, KeyModifiers.Meta, true)]
    [InlineData(Key.Y, KeyModifiers.Meta, KeyModifiers.Meta, false)]
    [InlineData(Key.Y, KeyModifiers.Control, KeyModifiers.Control, true)]
    [InlineData(Key.Z, KeyModifiers.Control | KeyModifiers.Shift, KeyModifiers.Control, true)]
    [InlineData(Key.Z, KeyModifiers.Control, KeyModifiers.Control, false)]
    public void IsRedoKey_PlatformKeys(Key key, KeyModifiers modifiers, KeyModifiers command, bool redo) =>
        Assert.Equal(redo, MarkdownEditor.IsRedoKey(key, modifiers, command));

    [Fact(DisplayName = "Editing keys work after the editor itself is given the focus, which passes it to the text")]
    public Task EditingKeys_WorkAfterEditorFocus() => session.RunAsync(() =>
    {
        var editor = Show("ab");
        editor.Focus();
        Dispatcher.UIThread.RunJobs();
        editor.CaretOffset = 2;

        Press(editor, Key.Back);
        Press(editor, Key.Enter);

        Assert.Matches("^a\r?\n$", editor.Markdown);
        Assert.True(editor.TextEditor.TextArea.IsFocused);
    });

    [Fact(DisplayName = "The redo key redoes the last edit undone")]
    public Task RedoKey_Redoes() => session.RunAsync(() =>
    {
        var editor = Show("a");
        editor.CaretOffset = 1;
        TypeText(editor, "b");
        editor.Undo();

        Press(editor, Key.Z, Command | KeyModifiers.Shift);

        Assert.Equal("ab", editor.Markdown);
    });

    [Fact(DisplayName = "A key with Cmd or Ctrl that nothing takes types nothing, and AltGr and plain keys still type")]
    public Task CommandKey_TypesNothing() => session.RunAsync(() =>
    {
        var editor = Show("text");
        editor.CaretOffset = 4;

        Press(editor, Key.J, Command | KeyModifiers.Shift);
        TypeText(editor, "J");
        Press(editor, Key.Q, KeyModifiers.Control | KeyModifiers.Alt);
        TypeText(editor, "@");
        Press(editor, Key.X);
        TypeText(editor, "x");

        Assert.Equal("text@x", editor.Markdown);
    });

    [Fact(DisplayName = "Text after Cmd or Ctrl pressed alone is typed, as an emoji from the macOS picker is")]
    public Task ModifierAlone_KeepsText() => session.RunAsync(() =>
    {
        var editor = Show("text");
        editor.CaretOffset = 4;

        Press(editor, Key.LeftCtrl, KeyModifiers.Control);
        Press(editor, Key.LWin, KeyModifiers.Control | KeyModifiers.Meta);
        TypeText(editor, "\U0001F600");

        Assert.Equal("text\U0001F600", editor.Markdown);
    });

    [Fact(DisplayName = "Cut, Copy, PasteAsync and SelectAll work on the selection and the clipboard, one step to undo each")]
    public Task ClipboardCommands_Work() => session.RunAsync(async () =>
    {
        var editor = Show("one two");

        editor.SelectAll();
        Assert.Equal(7, editor.SelectionLength);
        editor.Select(4, 3);
        editor.Copy();
        editor.Select(0, 0);
        await editor.PasteAsync();
        Assert.Equal("twoone two", editor.Markdown);
        editor.Select(3, 3);
        editor.Cut();
        Assert.Equal("two two", editor.Markdown);

        Assert.True(editor.Undo());
        Assert.Equal("twoone two", editor.Markdown);
        Assert.True(editor.Undo());
        Assert.Equal("one two", editor.Markdown);
    });

    [Fact(DisplayName = "Cut and PasteAsync change nothing in a read-only editor")]
    public Task ClipboardCommands_ReadOnly() => session.RunAsync(async () =>
    {
        var editor = Show("one two");
        editor.Select(0, 3);
        editor.Copy();
        editor.IsReadOnly = true;

        editor.Cut();
        editor.Select(7, 0);
        await editor.PasteAsync();

        Assert.Equal("one two", editor.Markdown);
    });

    [Fact(DisplayName = "With nothing selected, Cut takes the caret's line, as its key does")]
    public Task Cut_NothingSelected_TakesLine() => session.RunAsync(async () =>
    {
        var editor = Show("one\ntwo\nthree");
        editor.Select(5, 0);

        editor.Cut();
        editor.Select(0, 0);
        await editor.PasteAsync();

        Assert.Equal("two\none\nthree", editor.Markdown);
    });

    /// <summary>The command modifier AvaloniaEdit's keys do not take, which these tests make the platform's.</summary>
    private static KeyModifiers OtherCommand =>
        MarkdownEditor.TextEditorCommandModifiers == KeyModifiers.Meta ? KeyModifiers.Control : KeyModifiers.Meta;

    [Fact(DisplayName = "Where AvaloniaEdit's keys take another modifier, the platform's keys select all, copy, cut and paste")]
    public Task PlatformTextKeys_OtherModifier_Clipboard() => session.RunAsync(() =>
    {
        using var keys = PlatformKeys.Use(OtherCommand);
        var editor = Show("one two");

        Press(editor, Key.A, OtherCommand);
        Assert.Equal(7, editor.SelectionLength);
        editor.Select(4, 3);
        Press(editor, Key.C, OtherCommand);
        editor.Select(0, 0);
        Press(editor, Key.V, OtherCommand);
        Assert.Equal("twoone two", editor.Markdown);
        editor.Select(3, 3);
        Press(editor, Key.X, OtherCommand);
        Assert.Equal("two two", editor.Markdown);
    });

    [Fact(DisplayName = "Where AvaloniaEdit's keys take another modifier, the platform's undo key undoes one step")]
    public Task PlatformTextKeys_OtherModifier_Undo() => session.RunAsync(() =>
    {
        using var keys = PlatformKeys.Use(OtherCommand);
        var editor = Show("a");
        editor.CaretOffset = 1;
        TypeText(editor, "b");
        editor.Select(0, 0);
        TypeText(editor, "c");

        Press(editor, Key.Z, OtherCommand);

        Assert.Equal("ab", editor.Markdown);
    });

    [Fact(DisplayName = "A platform text key the editor takes types nothing of its letter")]
    public Task PlatformTextKeys_OtherModifier_TypeNothing() => session.RunAsync(() =>
    {
        using var keys = PlatformKeys.Use(OtherCommand);
        var editor = Show("text");

        Press(editor, Key.A, OtherCommand);
        TypeText(editor, "a");

        Assert.Equal("text", editor.Markdown);
        Assert.Equal(4, editor.SelectionLength);
    });

    [Fact(DisplayName = "Where AvaloniaEdit's keys take the platform's modifier, each text key runs once")]
    public Task PlatformTextKeys_SameModifier_RunOnce() => session.RunAsync(() =>
    {
        using var keys = PlatformKeys.Use(MarkdownEditor.TextEditorCommandModifiers);
        var editor = Show("a");
        editor.CaretOffset = 1;
        TypeText(editor, "b");
        editor.Select(0, 0);
        TypeText(editor, "c");

        Press(editor, Key.Z, MarkdownEditor.TextEditorCommandModifiers);

        Assert.Equal("ab", editor.Markdown);
    });
}

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;

namespace Polhem.Markdown.Avalonia.UnitTests;

[Collection(HeadlessCollection.Name)]
public class MarkdownEditorCommandTests(HeadlessSession session)
{
    private static MarkdownEditor Show(string markdown)
    {
        var editor = new MarkdownEditor { Markdown = markdown };
        var window = new Window { Width = 600, Height = 400, Content = editor };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        editor.TextEditor.TextArea.Focus();
        return editor;
    }

    private static void Press(MarkdownEditor editor, Key key, KeyModifiers modifiers = KeyModifiers.None) =>
        editor.TextEditor.TextArea.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key, KeyModifiers = modifiers });

    private static KeyModifiers Command =>
        Application.Current?.PlatformSettings?.HotkeyConfiguration.CommandModifiers ?? KeyModifiers.Control;

    [Fact(DisplayName = "A format wraps the selection, keeps it selected, and one undo takes it back")]
    public Task ApplyFormat_IsOneUndoStep() => session.RunAsync(() =>
    {
        var editor = Show("a word b");
        editor.TextEditor.Select(2, 4);

        editor.ApplyFormat(MarkdownFormat.Bold);

        Assert.Equal("a **word** b", editor.Markdown);
        Assert.Equal("word", editor.TextEditor.SelectedText);
        Assert.True(editor.Undo());
        Assert.Equal("a word b", editor.Markdown);
    });

    [Fact(DisplayName = "The heading cycle makes the line a deeper heading each time, and one undo takes a step back")]
    public Task CycleHeading_IsOneUndoStepEachTime() => session.RunAsync(() =>
    {
        var editor = Show("title");

        editor.CycleHeading();
        editor.CycleHeading();

        Assert.Equal("## title", editor.Markdown);
        Assert.True(editor.Undo());
        Assert.Equal("# title", editor.Markdown);
    });

    [Fact(DisplayName = "The heading cycle does nothing while the editor is read-only")]
    public Task CycleHeading_ReadOnly_DoesNothing() => session.RunAsync(() =>
    {
        var editor = Show("title");
        editor.IsReadOnly = true;

        editor.CycleHeading();

        Assert.Equal("title", editor.Markdown);
    });

    [Fact(DisplayName = "A rule is inserted below the line, with the caret on the line after it")]
    public Task ApplyFormat_HorizontalRule_InsertsBelow() => session.RunAsync(() =>
    {
        var editor = Show("text");
        editor.CaretOffset = 4;

        editor.ApplyFormat(MarkdownFormat.HorizontalRule);

        Assert.Equal("text\n\n---\n", editor.Markdown);
        Assert.Equal(10, editor.CaretOffset);
    });

    [Theory(DisplayName = "The command shortcuts apply bold, italic, a link and inline code")]
    [InlineData(Key.B, "**x**")]
    [InlineData(Key.I, "*x*")]
    [InlineData(Key.K, "[x](url)")]
    [InlineData(Key.E, "`x`")]
    public Task Shortcut_AppliesFormat(Key key, string expected) => session.RunAsync(() =>
    {
        var editor = Show("x");
        editor.TextEditor.Select(0, 1);

        Press(editor, key, Command);

        Assert.Equal(expected, editor.Markdown);
    });

    [Fact(DisplayName = "Enter on a list item starts the next one, and on an empty item ends the list")]
    public Task Enter_ContinuesAndEndsList() => session.RunAsync(() =>
    {
        var editor = Show("1. one");
        editor.CaretOffset = 6;

        Press(editor, Key.Enter);
        Assert.Equal("1. one\n2. ", editor.Markdown);
        Assert.Equal(10, editor.CaretOffset);

        Press(editor, Key.Enter);
        Assert.Equal("1. one\n", editor.Markdown);
    });

    [Fact(DisplayName = "Enter outside a list inserts a plain new line")]
    public Task Enter_OutsideList_IsPlain() => session.RunAsync(() =>
    {
        var editor = Show("text");
        editor.CaretOffset = 4;

        Press(editor, Key.Enter);

        Assert.Equal("text\n", editor.Markdown);
    });

    [Fact(DisplayName = "Tab and Shift+Tab move a list item in and out")]
    public Task Tab_MovesListItem() => session.RunAsync(() =>
    {
        var editor = Show("- a\n- b");
        editor.CaretOffset = 7;

        Press(editor, Key.Tab);
        Assert.Equal("- a\n  - b", editor.Markdown);

        Press(editor, Key.Tab, KeyModifiers.Shift);
        Assert.Equal("- a\n- b", editor.Markdown);
    });

    [Fact(DisplayName = "A read-only editor applies no format and leaves the keys alone")]
    public Task ReadOnly_ChangesNothing() => session.RunAsync(() =>
    {
        var editor = Show("- a");
        editor.IsReadOnly = true;
        editor.TextEditor.Select(2, 1);

        editor.ApplyFormat(MarkdownFormat.Bold);
        Press(editor, Key.B, Command);
        editor.CaretOffset = 3;
        Press(editor, Key.Enter);

        Assert.Equal("- a", editor.Markdown);
    });

    [Theory(DisplayName = "Cmd+Up and Cmd+Down on macOS, and Ctrl+Home and Ctrl+End elsewhere, go to the document's ends")]
    [InlineData(Key.Up, KeyModifiers.Meta, KeyModifiers.Meta, false, false)]
    [InlineData(Key.Down, KeyModifiers.Meta | KeyModifiers.Shift, KeyModifiers.Meta, true, true)]
    [InlineData(Key.Home, KeyModifiers.Control, KeyModifiers.Control, false, false)]
    [InlineData(Key.End, KeyModifiers.Control | KeyModifiers.Shift, KeyModifiers.Control, true, true)]
    public void DocumentKey_PlatformKeys(Key key, KeyModifiers modifiers, KeyModifiers command, bool toEnd, bool extend) =>
        Assert.Equal((toEnd, extend), MarkdownEditor.DocumentKey(key, modifiers, command));

    [Theory(DisplayName = "Other keys are left to the line: Ctrl+Up elsewhere, Cmd+Home on macOS, and keys with Alt")]
    [InlineData(Key.Up, KeyModifiers.Control, KeyModifiers.Control)]
    [InlineData(Key.Home, KeyModifiers.Meta, KeyModifiers.Meta)]
    [InlineData(Key.Down, KeyModifiers.Meta | KeyModifiers.Alt, KeyModifiers.Meta)]
    [InlineData(Key.End, KeyModifiers.None, KeyModifiers.Control)]
    public void DocumentKey_OtherKeys_Null(Key key, KeyModifiers modifiers, KeyModifiers command) =>
        Assert.Null(MarkdownEditor.DocumentKey(key, modifiers, command));

    [Fact(DisplayName = "The key to the end moves the caret there and scrolls it into view, read-only too")]
    public Task DocumentEnd_MovesAndScrolls() => session.RunAsync(() =>
    {
        var editor = Show(string.Join('\n', Enumerable.Range(1, 200).Select(line => "line " + line)));
        editor.IsReadOnly = true;
        editor.CaretOffset = 3;
        var end = Command == KeyModifiers.Meta ? Key.Down : Key.End;

        Press(editor, end, Command);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(editor.Markdown!.Length, editor.CaretOffset);
        Assert.Equal(0, editor.SelectionLength);
        Assert.True(editor.TextEditor.TextArea.TextView.ScrollOffset.Y > 0);
    });

    [Fact(DisplayName = "With Shift, the key to the start extends the selection from its anchor to the start")]
    public Task DocumentStart_Shift_ExtendsSelection() => session.RunAsync(() =>
    {
        var editor = Show("one two three");
        editor.Select(4, 3);
        var start = Command == KeyModifiers.Meta ? Key.Up : Key.Home;

        Press(editor, start, Command | KeyModifiers.Shift);

        Assert.Equal((0, 4), (editor.SelectionStart, editor.SelectionLength));
        Assert.Equal(0, editor.CaretOffset);
    });
}

using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;

namespace Polhem.Markdown.Avalonia.UnitTests;

/// <summary>Tab and Shift+Tab in a pipe table, and <see cref="MarkdownEditor.FormatTable"/>.</summary>
[Collection(HeadlessCollection.Name)]
public class MarkdownEditorTableTests(HeadlessSession session)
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

    [Fact(DisplayName = "Tab aligns the table and selects the next cell, Shift+Tab goes back, and one undo takes each back")]
    public Task Tab_MovesAndAligns() => session.RunAsync(() =>
    {
        var editor = Show("|a|bb|\n|-|-|\n|ccc|d|");
        editor.CaretOffset = 2;

        Press(editor, Key.Tab);
        Assert.Equal("| a   | bb  |\n| --- | --- |\n| ccc | d   |", editor.Markdown);
        Assert.Equal("bb", editor.SelectedText);

        Press(editor, Key.Tab, KeyModifiers.Shift);
        Assert.Equal("a", editor.SelectedText);
        Assert.Equal("| a   | bb  |\n| --- | --- |\n| ccc | d   |", editor.Markdown);

        Assert.True(editor.Undo());
        Assert.Equal("|a|bb|\n|-|-|\n|ccc|d|", editor.Markdown);
        Assert.False(editor.Undo());
    });

    [Fact(DisplayName = "Tab in the last cell adds a row, with the caret in its first cell")]
    public Task Tab_LastCell_AddsRow() => session.RunAsync(() =>
    {
        var editor = Show("| a | b |\n|---|---|\n| c | d |");
        editor.CaretOffset = editor.Markdown!.Length - 2;

        Press(editor, Key.Tab);

        Assert.Equal("| a   | b   |\n| --- | --- |\n| c   | d   |\n|     |     |", editor.Markdown);
        Assert.Equal(44, editor.CaretOffset);
        Assert.Equal(0, editor.SelectionLength);
    });

    [Fact(DisplayName = "FormatTable aligns the table and keeps the caret in its text, as one step to undo")]
    public Task FormatTable_Aligns() => session.RunAsync(() =>
    {
        var editor = Show("intro\n\n|名稱|b|\n|:-|-:|\n|abc|中文字|");
        editor.CaretOffset = 9;

        editor.FormatTable();

        Assert.Equal("intro\n\n| 名稱 |      b |\n| :--- | -----: |\n| abc  | 中文字 |", editor.Markdown);
        Assert.Equal(10, editor.CaretOffset);
        Assert.True(editor.Undo());
        Assert.Equal("intro\n\n|名稱|b|\n|:-|-:|\n|abc|中文字|", editor.Markdown);
    });

    [Fact(DisplayName = "FormatTable does nothing outside a table or while the editor is read-only")]
    public Task FormatTable_OutsideOrReadOnly_DoesNothing() => session.RunAsync(() =>
    {
        var editor = Show("text\n\n|a|b|\n|-|-|");
        editor.CaretOffset = 2;
        editor.FormatTable();
        Assert.Equal("text\n\n|a|b|\n|-|-|", editor.Markdown);

        editor.IsReadOnly = true;
        editor.CaretOffset = 8;
        editor.FormatTable();
        Press(editor, Key.Tab);
        Assert.Equal("text\n\n|a|b|\n|-|-|", editor.Markdown);
    });
}

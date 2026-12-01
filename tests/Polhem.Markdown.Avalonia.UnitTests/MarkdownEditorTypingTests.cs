using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;

namespace Polhem.Markdown.Avalonia.UnitTests;

/// <summary>What typing over a selection does: a Markdown marker wraps it.</summary>
[Collection(HeadlessCollection.Name)]
public class MarkdownEditorTypingTests(HeadlessSession session)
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

    private static void Text(MarkdownEditor editor, string text) =>
        editor.TextEditor.TextArea.RaiseEvent(new TextInputEventArgs { RoutedEvent = InputElement.TextInputEvent, Text = text });

    /// <summary>
    /// Types a character with Shift and a key, as macOS reports it: Shift, then the key as one an input source processed,
    /// then the text.
    /// </summary>
    private static void TypeKey(MarkdownEditor editor, string character)
    {
        Press(editor, Key.LeftShift, KeyModifiers.Shift);
        Press(editor, Key.ImeProcessed, KeyModifiers.Shift);
        Text(editor, character);
    }

    [Theory(DisplayName = "A marker typed over the selection wraps it, keeps it selected, and one undo takes it back")]
    [InlineData("*", "a *word* b")]
    [InlineData("_", "a _word_ b")]
    [InlineData("`", "a `word` b")]
    [InlineData("~", "a ~word~ b")]
    [InlineData("[", "a [word] b")]
    [InlineData("(", "a (word) b")]
    public Task Marker_WrapsSelection(string marker, string expected) => session.RunAsync(() =>
    {
        var editor = Show("a word b");
        editor.Select(2, 4);

        TypeKey(editor, marker);

        Assert.Equal(expected, editor.Markdown);
        Assert.Equal("word", editor.SelectedText);
        Assert.True(editor.Undo());
        Assert.Equal("a word b", editor.Markdown);
    });

    [Fact(DisplayName = "An asterisk typed twice over the selection makes it bold")]
    public Task Asterisk_Twice_MakesBold() => session.RunAsync(() =>
    {
        var editor = Show("a word b");
        editor.Select(2, 4);

        TypeKey(editor, "*");
        TypeKey(editor, "*");

        Assert.Equal("a **word** b", editor.Markdown);
        Assert.Equal("word", editor.SelectedText);
    });

    [Fact(DisplayName = "With nothing selected a marker is typed as usual, with no closing marker added")]
    public Task Marker_NoSelection_TypedAsUsual() => session.RunAsync(() =>
    {
        var editor = Show("a b");
        editor.CaretOffset = 2;

        TypeKey(editor, "*");
        TypeKey(editor, "(");

        Assert.Equal("a *(b", editor.Markdown);
    });

    [Fact(DisplayName = "A marker an input method composed from several keys, or text with no key, replaces the selection")]
    public Task Marker_FromInputMethod_TypedAsUsual() => session.RunAsync(() =>
    {
        var editor = Show("a word b");

        editor.Select(2, 4);
        Press(editor, Key.ImeProcessed);
        Press(editor, Key.ImeProcessed);
        Press(editor, Key.ImeProcessed);
        Text(editor, "*");
        Assert.Equal("a * b", editor.Markdown);

        editor.Select(2, 1);
        Text(editor, "_");
        Assert.Equal("a _ b", editor.Markdown);
    });

    [Fact(DisplayName = "A marker still wraps a selection made with the keyboard, and after a command shortcut")]
    public Task Marker_AfterKeyboardSelectionAndShortcut_Wraps() => session.RunAsync(() =>
    {
        var editor = Show("a word b");
        editor.CaretOffset = 2;

        for (var i = 0; i < 4; i++)
        {
            Press(editor, Key.Right, KeyModifiers.Shift);
        }
        Press(editor, Key.LeftCtrl, KeyModifiers.Control);
        Press(editor, Key.C, KeyModifiers.Control);
        TypeKey(editor, "*");

        Assert.Equal("a *word* b", editor.Markdown);
    });

    [Fact(DisplayName = "A marker typed over the proposed text of a pending preview does not wrap it")]
    public Task Marker_OverPreview_DoesNotWrap() => session.RunAsync(() =>
    {
        var editor = Show("one two three");
        var preview = editor.PreviewReplace(4, 3, "2");
        editor.Select(7, 1);

        TypeKey(editor, "*");

        Assert.Equal("one two2 three", editor.Markdown);
        Assert.True(preview.IsPending);
    });

    [Fact(DisplayName = "A read-only editor wraps nothing")]
    public Task Marker_ReadOnly_DoesNothing() => session.RunAsync(() =>
    {
        var editor = Show("a word b");
        editor.IsReadOnly = true;
        editor.Select(2, 4);

        TypeKey(editor, "*");

        Assert.Equal("a word b", editor.Markdown);
    });
}

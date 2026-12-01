using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Threading;

namespace Polhem.Markdown.Avalonia.UnitTests;

/// <summary>What typing or pasting over a selection does: a Markdown marker wraps it, and an address makes it a link.</summary>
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

    private static KeyModifiers Command =>
        Application.Current?.PlatformSettings?.HotkeyConfiguration.CommandModifiers ?? KeyModifiers.Control;

    private static Task SetClipboardAsync(MarkdownEditor editor, string text) =>
        TopLevel.GetTopLevel(editor)!.Clipboard!.SetTextAsync(text);

    [Fact(DisplayName = "PasteAsync makes the selection a link to an address on the clipboard, and one undo takes it back")]
    public Task PasteAsync_Address_MakesLink() => session.RunAsync(async () =>
    {
        var editor = Show("see docs now");
        await SetClipboardAsync(editor, "https://example.com/docs");
        editor.Select(4, 4);

        await editor.PasteAsync();

        Assert.Equal("see [docs](https://example.com/docs) now", editor.Markdown);
        Assert.Equal(36, editor.CaretOffset);
        Assert.True(editor.Undo());
        Assert.Equal("see docs now", editor.Markdown);
    });

    [Fact(DisplayName = "The paste key makes the selection a link to an address on the clipboard")]
    public Task PasteKey_Address_MakesLink() => session.RunAsync(async () =>
    {
        var editor = Show("see docs now");
        await SetClipboardAsync(editor, "mailto:ann@example.com");
        editor.Select(4, 4);

        Press(editor, Key.V, Command);
        await editor.KeyPaste;

        Assert.Equal("see [docs](mailto:ann@example.com) now", editor.Markdown);
    });

    [Fact(DisplayName = "The paste key over a selection pastes other text as usual")]
    public Task PasteKey_OtherText_PastesAsUsual() => session.RunAsync(async () =>
    {
        var editor = Show("see docs now");
        await SetClipboardAsync(editor, "the guide");
        editor.Select(4, 4);

        Press(editor, Key.V, Command);
        await editor.KeyPaste;
        for (var i = 0; i < 10 && editor.Markdown == "see docs now"; i++)
        {
            await Task.Delay(10);
            Dispatcher.UIThread.RunJobs();
        }

        Assert.Equal("see the guide now", editor.Markdown);
    });

    [Theory(DisplayName = "An address with a refused scheme, or one pasted over lines or nothing, is pasted as usual")]
    [InlineData("javascript:alert(1)", 4, 4, "see javascript:alert(1) now")]
    [InlineData("https://example.com", 4, 0, "see https://example.comdocs now")]
    [InlineData("https://example.com", 0, 12, "https://example.com")]
    public Task PasteAsync_Otherwise_PastesAsUsual(string pasted, int start, int length, string expected) => session.RunAsync(async () =>
    {
        var editor = Show(length == 12 ? "see\ndocs\nnow" : "see docs now");
        await SetClipboardAsync(editor, pasted);
        editor.Select(start, length);

        await editor.PasteAsync();

        Assert.Equal(expected, editor.Markdown);
    });

    [Fact(DisplayName = "An address pasted over the proposed text of a pending preview makes no link")]
    public Task PasteAsync_OverPreview_MakesNoLink() => session.RunAsync(async () =>
    {
        var editor = Show("one two three");
        var preview = editor.PreviewReplace(4, 3, "2");
        await SetClipboardAsync(editor, "https://example.com");
        editor.Select(7, 1);

        await editor.PasteAsync();

        Assert.DoesNotContain("](", editor.Markdown, StringComparison.Ordinal);
        Assert.True(preview.IsPending);
    });
}

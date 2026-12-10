using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.TextInput;
using Avalonia.Threading;

namespace Polhem.Markdown.Avalonia.UnitTests;

/// <summary>What the editor tells the platform's input method about the text around the caret.</summary>
[Collection(HeadlessCollection.Name)]
public class MarkdownEditorInputMethodTests(HeadlessSession session)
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

    private static TextInputMethodClient? RequestClient(MarkdownEditor editor)
    {
        var args = new TextInputMethodClientRequestedEventArgs { RoutedEvent = InputElement.TextInputMethodClientRequestedEvent };
        editor.TextEditor.TextArea.RaiseEvent(args);
        return args.Client;
    }

    [Theory(DisplayName = "The caret is reported as an offset into its line, counted from 0, inside the line's text")]
    [InlineData(0, "first", 0)]
    [InlineData(3, "first", 3)]
    [InlineData(5, "first", 5)]
    [InlineData(6, "second", 0)]
    [InlineData(12, "second", 6)]
    public Task Caret_IsOffsetIntoLine(int caret, string line, int expected) => session.RunAsync(() =>
    {
        var editor = Show("first\nsecond");
        editor.CaretOffset = caret;

        var client = RequestClient(editor);

        Assert.NotNull(client);
        Assert.Equal(line, client.SurroundingText);
        Assert.Equal(new TextSelection(expected, expected), client.Selection);
    });

    [Fact(DisplayName = "A selection on the caret's line is reported as offsets into that line")]
    public Task Selection_OnLine() => session.RunAsync(() =>
    {
        var editor = Show("first\nsecond");
        editor.Select(8, 3);

        var client = RequestClient(editor);

        Assert.NotNull(client);
        Assert.Equal(new TextSelection(2, 5), client.Selection);
    });

    [Fact(DisplayName = "A selection that reaches past the caret's line is cut at the line's ends")]
    public Task Selection_AcrossLines_IsCut() => session.RunAsync(() =>
    {
        var editor = Show("first\nsecond\nthird");
        editor.Select(3, 6);

        var client = RequestClient(editor);

        Assert.NotNull(client);
        var length = client.SurroundingText.Length;
        Assert.InRange(client.Selection.Start, 0, length);
        Assert.InRange(client.Selection.End, 0, length);
    });

    [Fact(DisplayName = "A selection set by the input method selects that part of the caret's line")]
    public Task SetSelection_SelectsOnLine() => session.RunAsync(() =>
    {
        var editor = Show("first\nsecond");
        editor.CaretOffset = 6;
        var client = RequestClient(editor);
        Assert.NotNull(client);

        client.Selection = new TextSelection(1, 4);

        Assert.Equal("eco", editor.SelectedText);
        Assert.Equal(10, editor.CaretOffset);
    });

    [Fact(DisplayName = "A selection set past the line's end stops at the end of the line")]
    public Task SetSelection_PastEnd_IsCut() => session.RunAsync(() =>
    {
        var editor = Show("first\nsecond");
        editor.CaretOffset = 0;
        var client = RequestClient(editor);
        Assert.NotNull(client);

        client.Selection = new TextSelection(6, 6);

        Assert.Equal(5, editor.CaretOffset);
    });

    [Fact(DisplayName = "The cursor rectangle follows the caret, in the text area's coordinates")]
    public Task CursorRectangle_FollowsCaret() => session.RunAsync(() =>
    {
        var editor = Show("first\nsecond");
        editor.CaretOffset = 0;
        var client = RequestClient(editor);
        Assert.NotNull(client);
        var atStart = client.CursorRectangle;

        editor.CaretOffset = 12;
        Dispatcher.UIThread.RunJobs();
        var atEnd = client.CursorRectangle;

        Assert.True(atStart.Height > 0);
        Assert.True(atEnd.X > atStart.X);
        Assert.True(atEnd.Y > atStart.Y);
    });

    [Fact(DisplayName = "Moving the caret tells the input method that the caret, the line and the selection changed")]
    public Task CaretMove_RaisesChanges() => session.RunAsync(() =>
    {
        var editor = Show("first\nsecond");
        editor.CaretOffset = 0;
        var client = RequestClient(editor);
        Assert.NotNull(client);
        var raised = new List<string>();
        client.CursorRectangleChanged += (_, _) => raised.Add("cursor");
        client.SurroundingTextChanged += (_, _) => raised.Add("text");
        client.SelectionChanged += (_, _) => raised.Add("selection");

        editor.CaretOffset = 8;

        Assert.Contains("cursor", raised);
        Assert.Contains("text", raised);
        Assert.Contains("selection", raised);
    });

    [Fact(DisplayName = "An edit that leaves the caret where it is still tells the input method that the line changed")]
    public Task EditWithoutCaretMove_RaisesTextChange() => session.RunAsync(() =>
    {
        var editor = Show("first");
        editor.CaretOffset = 2;
        var client = RequestClient(editor);
        Assert.NotNull(client);
        var raised = 0;
        client.SurroundingTextChanged += (_, _) => raised++;

        editor.TextEditor.Document.Remove(2, 1);

        Assert.Equal(2, editor.CaretOffset);
        Assert.True(raised > 0);
        Assert.Equal("fist", client.SurroundingText);
    });

    [Fact(DisplayName = "The client names the text area as the visual the text is drawn in")]
    public Task TextViewVisual_IsTextArea() => session.RunAsync(() =>
    {
        var editor = Show("first");

        var client = RequestClient(editor);

        Assert.NotNull(client);
        Assert.Same(editor.TextEditor.TextArea, client.TextViewVisual);
        Assert.True(client.SupportsSurroundingText);
        Assert.False(client.SupportsPreedit);
    });

    [Fact(DisplayName = "A read-only editor gives the input method no client")]
    public Task ReadOnly_NoClient() => session.RunAsync(() =>
    {
        var editor = Show("first");
        editor.IsReadOnly = true;
        Dispatcher.UIThread.RunJobs();

        Assert.Null(RequestClient(editor));
    });
}

using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using AvaloniaEdit.Editing;

namespace Polhem.Markdown.Avalonia.UnitTests;

[Collection(HeadlessCollection.Name)]
public class MarkdownEditorGutterTests(HeadlessSession session)
{
    private static MarkdownEditor Show(Action<MarkdownEditor>? setUp = null)
    {
        var editor = new MarkdownEditor { Markdown = "10 lines\n## Section 2" };
        setUp?.Invoke(editor);
        var window = new Window { Width = 600, Height = 300, Content = editor };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return editor;
    }

    /// <summary>How far the text starts past the right edge of the line numbers.</summary>
    private static double Gap(MarkdownEditor editor)
    {
        var textArea = editor.TextEditor.TextArea;
        var numbers = textArea.LeftMargins.OfType<LineNumberMargin>().Single();
        var numbersEnd = numbers.TranslatePoint(new Point(numbers.Bounds.Width, 0), editor)!.Value.X;
        return textArea.TextView.TranslatePoint(default, editor)!.Value.X - numbersEnd;
    }

    [Fact(DisplayName = "The text starts past the line numbers by LineNumbersPadding, 10 by default")]
    public Task Text_StartsPastNumbers() => session.RunAsync(() =>
    {
        Assert.True(Gap(Show()) >= 10);
        Assert.True(Gap(Show(editor => editor.LineNumbersPadding = 24)) >= 24);
        Assert.Throws<ArgumentException>(() => new MarkdownEditor { LineNumbersPadding = -1 });
    });

    [Fact(DisplayName = "Without line numbers the text starts at the editor's edge")]
    public Task NoLineNumbers_NoGap() => session.RunAsync(() =>
    {
        var editor = Show(editor => editor.ShowLineNumbers = false);

        Assert.Equal(0, editor.TextEditor.TextArea.TextView.TranslatePoint(default, editor)!.Value.X, 1);

        editor.ShowLineNumbers = true;
        Dispatcher.UIThread.RunJobs();
        Assert.True(Gap(editor) >= 10);
    });
}

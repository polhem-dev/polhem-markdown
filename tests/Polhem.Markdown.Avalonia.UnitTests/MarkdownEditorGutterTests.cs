using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.Controls.Documents;
using Avalonia.Media;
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

    private static LineNumberMargin Numbers(MarkdownEditor editor) =>
        editor.TextEditor.TextArea.LeftMargins.OfType<LineNumberMargin>().Single();

    private static FontFamily NumbersFont(MarkdownEditor editor) =>
        Numbers(editor).GetValue(TextElement.FontFamilyProperty);

    [Fact(DisplayName = "With a proportional text font, the line numbers of a long document keep a monospaced font, digits of one width")]
    public Task LineNumbers_KeepMonospacedFont() => session.RunAsync(() =>
    {
        var editor = new MarkdownEditor
        {
            Markdown = string.Join('\n', Enumerable.Range(1, 40).Select(line => "line " + line)),
            CodeFontFamily = new FontFamily("Helvetica, Arial"),
        };
        var window = new Window { Width = 600, Height = 300, Content = editor };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var font = NumbersFont(editor);
        Assert.Equal(MarkdownEditor.CodeFontFamilyProperty.GetDefaultValue(typeof(MarkdownEditor)), font);
        Assert.NotEqual(editor.CodeFontFamily, font);

        // Every number from 19 to 24 is as wide as the others in the margin's font, so the column lines up.
        var typeface = new Typeface(font);
        var widths = Enumerable.Range(19, 6)
            .Select(number => new FormattedText(number.ToString(System.Globalization.CultureInfo.InvariantCulture),
                System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, typeface, 13, Brushes.Black).WidthIncludingTrailingWhitespace)
            .Distinct()
            .ToList();
        Assert.Single(widths);
    });

    [Fact(DisplayName = "LineNumbersFontFamily sets the line numbers' font, and they keep it when shown again")]
    public Task LineNumbersFontFamily_Applies() => session.RunAsync(() =>
    {
        var editor = Show();
        var menlo = new FontFamily("Menlo");

        editor.LineNumbersFontFamily = menlo;
        Assert.Equal(menlo, NumbersFont(editor));

        editor.ShowLineNumbers = false;
        editor.ShowLineNumbers = true;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(menlo, NumbersFont(editor));
    });
}

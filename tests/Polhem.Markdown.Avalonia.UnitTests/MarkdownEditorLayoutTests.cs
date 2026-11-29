using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using AvaloniaEdit.Rendering;

namespace Polhem.Markdown.Avalonia.UnitTests;

[Collection(HeadlessCollection.Name)]
public class MarkdownEditorLayoutTests(HeadlessSession session)
{
    private static MarkdownEditor Show(string markdown, Action<MarkdownEditor>? setUp = null)
    {
        var editor = new MarkdownEditor { Markdown = markdown };
        setUp?.Invoke(editor);
        var window = new Window { Width = 800, Height = 400, Content = editor };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        editor.TextEditor.TextArea.TextView.EnsureVisualLines();
        return editor;
    }

    private static VisualLineElement ElementAt(MarkdownEditor editor, int offset)
    {
        var textView = editor.TextEditor.TextArea.TextView;
        textView.EnsureVisualLines();
        var line = editor.TextEditor.Document.GetLineByOffset(offset);
        var column = offset - line.Offset;
        return textView.GetOrConstructVisualLine(line).Elements.First(element =>
            column >= element.RelativeTextOffset && column < element.RelativeTextOffset + element.DocumentLength);
    }

    [Fact(DisplayName = "LineSpacing makes each line that many times as tall as the font's natural line height")]
    public Task LineSpacing_ScalesLineHeight() => session.RunAsync(() =>
    {
        var plain = Show("one\ntwo").TextEditor.TextArea.TextView.DefaultLineHeight;

        var spaced = Show("one\ntwo", editor => editor.LineSpacing = 1.5).TextEditor.TextArea.TextView;

        Assert.Equal(plain * 1.5, spaced.DefaultLineHeight, 1);
        Assert.Throws<ArgumentException>(() => new MarkdownEditor { LineSpacing = 0 });
    });

    [Fact(DisplayName = "TextMaxWidth keeps the text in a centred column of that width, the line numbers beside it")]
    public Task TextMaxWidth_CentresColumn() => session.RunAsync(() =>
    {
        var editor = Show(new string('x', 400), editor => editor.TextMaxWidth = 300);
        var textView = editor.TextEditor.TextArea.TextView;
        var left = textView.TranslatePoint(default, editor)!.Value.X;
        var right = editor.Bounds.Width - left - textView.Bounds.Width;
        var margins = editor.TextEditor.TextArea.LeftMargins.Sum(margin => margin.Bounds.Width);

        Assert.InRange(textView.Bounds.Width, 297, 303);
        Assert.True(left > margins, "The line numbers are beside the column, not at the editor's edge.");
        Assert.InRange(left - margins - right, -20, 20);
    });

    [Fact(DisplayName = "By default the text takes the editor's whole width, and a column wider than the editor does too")]
    public Task TextMaxWidth_Default_FullWidth() => session.RunAsync(() =>
    {
        Assert.Equal(default, Show("text").TextEditor.Padding);
        Assert.Equal(default, Show("text", editor => editor.TextMaxWidth = 5000).TextEditor.Padding);
    });

    [Fact(DisplayName = "MonospaceFontFamily draws inline code and code blocks in its font, and the rest in CodeFontFamily")]
    public Task MonospaceFontFamily_DrawsCode() => session.RunAsync(async () =>
    {
        const string Text = "prose `code`\n\n```cs\nvar x = 1;\n```";
        var mono = new FontFamily("Courier New");
        var editor = Show(Text, editor =>
        {
            editor.CodeFontFamily = new FontFamily("Inter");
            editor.MonospaceFontFamily = mono;
        });
        await editor.ScanAsync();

        Assert.Equal(mono, ElementAt(editor, Text.IndexOf("code", StringComparison.Ordinal)).TextRunProperties.Typeface.FontFamily);
        Assert.Equal(mono, ElementAt(editor, Text.IndexOf("var", StringComparison.Ordinal)).TextRunProperties.Typeface.FontFamily);
        Assert.Equal(mono, ElementAt(editor, Text.IndexOf("1;", StringComparison.Ordinal)).TextRunProperties.Typeface.FontFamily);
        Assert.Equal(editor.CodeFontFamily, ElementAt(editor, 0).TextRunProperties.Typeface.FontFamily);

        editor.MonospaceFontFamily = null;
        Assert.Equal(editor.CodeFontFamily, ElementAt(editor, Text.IndexOf("var", StringComparison.Ordinal)).TextRunProperties.Typeface.FontFamily);
    });
}

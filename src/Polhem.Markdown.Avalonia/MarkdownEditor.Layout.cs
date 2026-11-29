using Avalonia;
using Avalonia.Media;
using AvaloniaEdit;

namespace Polhem.Markdown.Avalonia;

// How the text is laid out, for a host that edits prose: the space between lines, a column of reading width, and a
// monospaced font for code when the text's own font is not.
public partial class MarkdownEditor
{
    /// <summary>
    /// AvaloniaEdit's own line height factor, at which a line is as tall as the font's natural line height: the factor
    /// scales that height in proportion to this value.
    /// </summary>
    private static readonly double s_naturalLineHeightFactor = new TextEditorOptions().LineHeightFactor;

    /// <summary>Defines the <see cref="LineSpacing"/> property.</summary>
    public static readonly StyledProperty<double> LineSpacingProperty =
        AvaloniaProperty.Register<MarkdownEditor, double>(
            nameof(LineSpacing), 1, validate: value => double.IsFinite(value) && value > 0);

    /// <summary>Defines the <see cref="TextMaxWidth"/> property.</summary>
    public static readonly StyledProperty<double> TextMaxWidthProperty =
        AvaloniaProperty.Register<MarkdownEditor, double>(
            nameof(TextMaxWidth), double.PositiveInfinity, validate: value => !double.IsNaN(value) && value > 0);

    /// <summary>Defines the <see cref="MonospaceFontFamily"/> property.</summary>
    public static readonly StyledProperty<FontFamily?> MonospaceFontFamilyProperty =
        AvaloniaProperty.Register<MarkdownEditor, FontFamily?>(nameof(MonospaceFontFamily));

    /// <summary>
    /// Gets or sets the height of a line, as a multiple of the font's natural line height. 1 by default; about 1.25 suits
    /// prose, which reads well at a line about 1.5 times the font size.
    /// </summary>
    /// <remarks>It must be a finite number above 0.</remarks>
    public double LineSpacing
    {
        get => GetValue(LineSpacingProperty);
        set => SetValue(LineSpacingProperty, value);
    }

    /// <summary>
    /// Gets or sets the widest the text grows, without the line numbers, centred in the editor with the line numbers beside
    /// it, as <see cref="MarkdownReader.TextMaxWidth"/> keeps the viewer's text. By default
    /// <see cref="double.PositiveInfinity"/>: the text takes the editor's whole width.
    /// </summary>
    /// <remarks>Lines wrap at this width when <see cref="WordWrap"/> is on.</remarks>
    public double TextMaxWidth
    {
        get => GetValue(TextMaxWidthProperty);
        set => SetValue(TextMaxWidthProperty, value);
    }

    /// <summary>
    /// Gets or sets the font of inline code and fenced code blocks, or <see langword="null"/>, the default, for
    /// <see cref="CodeFontFamily"/>, the font of the rest of the text.
    /// </summary>
    /// <remarks>
    /// A host that sets <see cref="CodeFontFamily"/> to a proportional font for prose sets this to a monospaced one, so code
    /// keeps its indentation and alignment.
    /// </remarks>
    public FontFamily? MonospaceFontFamily
    {
        get => GetValue(MonospaceFontFamilyProperty);
        set => SetValue(MonospaceFontFamilyProperty, value);
    }

    private void OnLayoutPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        if (change.Property == LineSpacingProperty)
        {
            _editor.Options.LineHeightFactor = s_naturalLineHeightFactor * LineSpacing;
        }
        else if (change.Property == TextMaxWidthProperty)
        {
            InvalidateArrange();
        }
        else if (change.Property == MonospaceFontFamilyProperty)
        {
            _editor.TextArea.TextView.Redraw();
        }
    }

    /// <summary>
    /// Pads the text area on both sides so the text is at most <see cref="TextMaxWidth"/> wide and centred, with the line
    /// numbers beside it, in an editor <paramref name="width"/> wide.
    /// </summary>
    private void CentreText(double width)
    {
        var padding = 0.0;
        if (double.IsFinite(TextMaxWidth))
        {
            var textArea = _editor.TextArea;
            var margins = textArea.LeftMargins.Sum(margin => margin.IsVisible ? margin.DesiredSize.Width : 0);
            var scrollBar = Math.Max(0, _editor.Bounds.Width - textArea.Bounds.Width - _editor.Padding.Left - _editor.Padding.Right);
            padding = Math.Max(0, Math.Floor((width - scrollBar - margins - TextMaxWidth) / 2));
        }
        var thickness = new Thickness(padding, 0, padding, 0);
        if (_editor.Padding != thickness)
        {
            _editor.Padding = thickness;
        }
    }
}

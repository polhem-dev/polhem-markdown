using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using AvaloniaEdit.Editing;

namespace Polhem.Markdown.Avalonia;

// The line numbers: the space between them and the text, which AvaloniaEdit leaves out, so a line that starts with a digit
// or a # does not run into its number, and a font of their own, so they line up when the text's font is proportional.
public partial class MarkdownEditor
{
    /// <summary>Defines the <see cref="LineNumbersPadding"/> property.</summary>
    public static readonly StyledProperty<double> LineNumbersPaddingProperty =
        AvaloniaProperty.Register<MarkdownEditor, double>(
            nameof(LineNumbersPadding), 10, validate: value => double.IsFinite(value) && value >= 0);

    /// <summary>Defines the <see cref="LineNumbersFontFamily"/> property.</summary>
    public static readonly StyledProperty<FontFamily?> LineNumbersFontFamilyProperty =
        AvaloniaProperty.Register<MarkdownEditor, FontFamily?>(nameof(LineNumbersFontFamily));

    /// <summary>The space after the line numbers, the last of the text area's left margins.</summary>
    private readonly Control _lineNumbersGap = new() { Width = 10 };

    /// <summary>
    /// Gets or sets the space between the line numbers and the text, in device-independent pixels. 10 by default.
    /// </summary>
    /// <remarks>It applies while <see cref="ShowLineNumbers"/> is on, and must be a finite number of 0 or more.</remarks>
    public double LineNumbersPadding
    {
        get => GetValue(LineNumbersPaddingProperty);
        set => SetValue(LineNumbersPaddingProperty, value);
    }

    /// <summary>
    /// Gets or sets the font of the line numbers, or <see langword="null"/>, the default, for the default of
    /// <see cref="CodeFontFamily"/>, which is monospaced.
    /// </summary>
    /// <remarks>
    /// The numbers keep this font when <see cref="CodeFontFamily"/> is set, so with a proportional text font they still
    /// have digits of one width, right-aligned in a column. Set a font whose digits are of one width.
    /// </remarks>
    public FontFamily? LineNumbersFontFamily
    {
        get => GetValue(LineNumbersFontFamilyProperty);
        set => SetValue(LineNumbersFontFamilyProperty, value);
    }

    /// <summary>
    /// Gives AvaloniaEdit's line numbers their font. They take the text's font otherwise, and AvaloniaEdit makes them again
    /// when they are shown again, so this follows <see cref="ShowLineNumbers"/>.
    /// </summary>
    private void ApplyLineNumbersFont()
    {
        var font = LineNumbersFontFamily ?? CodeFontFamilyProperty.GetDefaultValue(typeof(MarkdownEditor));
        foreach (var margin in _editor.TextArea.LeftMargins.OfType<LineNumberMargin>())
        {
            margin.SetValue(TextElement.FontFamilyProperty, font);
        }
    }

    /// <summary>
    /// Puts the space after the line numbers. AvaloniaEdit inserts its line numbers and the line beside them at the start
    /// of the margins when they are shown, so the space stays after them.
    /// </summary>
    private void AddLineNumbersGap()
    {
        _lineNumbersGap.IsVisible = ShowLineNumbers;
        _editor.TextArea.LeftMargins.Add(_lineNumbersGap);
        ApplyLineNumbersFont();
    }

    private void OnGutterPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        if (change.Property == ShowLineNumbersProperty)
        {
            _lineNumbersGap.IsVisible = ShowLineNumbers;
            ApplyLineNumbersFont();
        }
        else if (change.Property == LineNumbersFontFamilyProperty)
        {
            ApplyLineNumbersFont();
        }
        else if (change.Property == LineNumbersPaddingProperty)
        {
            _lineNumbersGap.Width = LineNumbersPadding;
        }
    }
}

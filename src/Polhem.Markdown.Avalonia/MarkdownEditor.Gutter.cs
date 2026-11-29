using Avalonia;
using Avalonia.Controls;

namespace Polhem.Markdown.Avalonia;

// The space between the line numbers and the text, which AvaloniaEdit leaves out, so a line that starts with a digit or a
// # does not run into its number.
public partial class MarkdownEditor
{
    /// <summary>Defines the <see cref="LineNumbersPadding"/> property.</summary>
    public static readonly StyledProperty<double> LineNumbersPaddingProperty =
        AvaloniaProperty.Register<MarkdownEditor, double>(
            nameof(LineNumbersPadding), 10, validate: value => double.IsFinite(value) && value >= 0);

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
    /// Puts the space after the line numbers. AvaloniaEdit inserts its line numbers and the line beside them at the start
    /// of the margins when they are shown, so the space stays after them.
    /// </summary>
    private void AddLineNumbersGap()
    {
        _lineNumbersGap.IsVisible = ShowLineNumbers;
        _editor.TextArea.LeftMargins.Add(_lineNumbersGap);
    }

    private void OnGutterPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        if (change.Property == ShowLineNumbersProperty)
        {
            _lineNumbersGap.IsVisible = ShowLineNumbers;
        }
        else if (change.Property == LineNumbersPaddingProperty)
        {
            _lineNumbersGap.Width = LineNumbersPadding;
        }
    }
}

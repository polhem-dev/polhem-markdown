using Avalonia;
using Avalonia.Controls.Documents;

namespace Polhem.Markdown.Avalonia;

// The spacing between blocks and the size and rule of headings, which an application can set to lay a text out the way
// its readers know, such as GitHub's (polhem-dev/polhem-markdown#223).
public partial class MarkdownViewer
{
    /// <summary>The space between top-level blocks while <see cref="BlockSpacing"/> is <see langword="null"/>.</summary>
    internal const double DefaultBlockSpacing = 8;

    /// <summary>Defines the <see cref="BlockSpacing"/> property.</summary>
    public static readonly StyledProperty<double?> BlockSpacingProperty =
        AvaloniaProperty.Register<MarkdownViewer, double?>(
            nameof(BlockSpacing), validate: value => value is null || (double.IsFinite(value.Value) && value.Value >= 0));

    /// <summary>Defines the <see cref="HeadingScale"/> property.</summary>
    public static readonly StyledProperty<IReadOnlyList<double>> HeadingScaleProperty =
        AvaloniaProperty.Register<MarkdownViewer, IReadOnlyList<double>>(
            nameof(HeadingScale), Array.AsReadOnly([1.5, 1.3, 1.15, 1.0, 1.0, 1.0]), validate: IsHeadingScale);

    /// <summary>Defines the <see cref="ShowHeadingRules"/> property.</summary>
    public static readonly StyledProperty<bool> ShowHeadingRulesProperty =
        AvaloniaProperty.Register<MarkdownViewer, bool>(nameof(ShowHeadingRules));

    /// <summary>
    /// Gets or sets the space between top-level blocks, as a multiple of the font size, or <see langword="null"/>, the
    /// default, for 8 pixels at any font size.
    /// </summary>
    /// <remarks>
    /// A multiple follows the font size the application sets: <c>1</c> leaves one line's font size between paragraphs, as
    /// GitHub does. Blocks inside a quote, an alert, a list or a collapsible section keep their own spacing.
    /// </remarks>
    public double? BlockSpacing
    {
        get => GetValue(BlockSpacingProperty);
        set => SetValue(BlockSpacingProperty, value);
    }

    /// <summary>
    /// Gets or sets the size of each heading level, from level 1 to level 6, as a multiple of the font size. The default
    /// is 1.5, 1.3, 1.15, 1, 1 and 1.
    /// </summary>
    /// <remarks>
    /// The list has exactly one positive value for each of the six levels; another list is refused with an
    /// <see cref="ArgumentException"/>. The title of front matter takes the size of level 1. GitHub's headings are 2, 1.5,
    /// 1.25, 1, 0.875 and 0.85.
    /// </remarks>
    public IReadOnlyList<double> HeadingScale
    {
        get => GetValue(HeadingScaleProperty);
        set => SetValue(HeadingScaleProperty, value);
    }

    /// <summary>
    /// Gets or sets whether a level 1 or level 2 heading draws a rule below it, in <see cref="RuleBrush"/>, as GitHub's
    /// headings do. The default is <see langword="false"/>.
    /// </summary>
    public bool ShowHeadingRules
    {
        get => GetValue(ShowHeadingRulesProperty);
        set => SetValue(ShowHeadingRulesProperty, value);
    }

    private static bool IsHeadingScale(IReadOnlyList<double> scale) =>
        scale is { Count: 6 } && scale.All(value => double.IsFinite(value) && value > 0);

    /// <summary>Applies the layout properties that need no rebuild, and returns whether the change needs one.</summary>
    private bool OnLayoutPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        if (change.Property == BlockSpacingProperty || change.Property == TextElement.FontSizeProperty)
        {
            UpdateBlockSpacing();
        }
        return change.Property == HeadingScaleProperty || change.Property == ShowHeadingRulesProperty;
    }

    private void UpdateBlockSpacing() =>
        _panel.Spacing = BlockSpacing is { } multiple ? multiple * GetValue(TextElement.FontSizeProperty) : DefaultBlockSpacing;
}

using Avalonia;

namespace Polhem.Markdown.Avalonia;

// Front matter shown at the top of the text (MarkdownOptions.ShowFrontMatter, polhem-dev/polhem-markdown#195).
public partial class MarkdownViewer
{
    /// <summary>Defines the <see cref="FrontMatterMoreLabel"/> property.</summary>
    public static readonly StyledProperty<string> FrontMatterMoreLabelProperty =
        AvaloniaProperty.Register<MarkdownViewer, string>(nameof(FrontMatterMoreLabel), "More");

    /// <summary>
    /// Gets or sets the label of the toggle that shows the fields of front matter beyond its title, date, authors and
    /// tags, when <see cref="MarkdownOptions.ShowFrontMatter"/> shows front matter. Set it to translate the label.
    /// </summary>
    public string FrontMatterMoreLabel
    {
        get => GetValue(FrontMatterMoreLabelProperty);
        set => SetValue(FrontMatterMoreLabelProperty, value);
    }

    /// <summary>
    /// Whether the reader opened the fields of the front matter, so a text that is set again, as an editor's preview is
    /// while front matter is being written, keeps them as the reader left them.
    /// </summary>
    internal bool IsFrontMatterOpen { get; set; }
}

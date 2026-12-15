using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using Polhem.Markdown.Model;

namespace Polhem.Markdown.Avalonia;

/// <summary>
/// Front matter, in the sizes and spaces of the Blazor viewer's stylesheet (the <c>.pmd-front-matter</c> rules): the
/// title as a level-one heading, a line of small, faded text with the date and the authors followed by the tags as
/// labels, and the other fields in a grid of keys and values behind a toggle, open in a print layout.
/// </summary>
internal sealed partial class MarkdownRenderer
{
    /// <summary>How much the faded parts of front matter keep of the text color; the stylesheet's opacity matches it.</summary>
    internal const double FrontMatterFadedOpacity = 0.7;

    private Border FrontMatter(FrontMatterNode frontMatter)
    {
        var fontSize = _viewer.GetValue(TextElement.FontSizeProperty);
        var panel = new StackPanel { Spacing = 4 };
        if (frontMatter.Title.Length > 0)
        {
            var title = FrontMatterText(frontMatter, frontMatter.Title);
            title.FontWeight = FontWeight.SemiBold;
            title.FontSize = fontSize * _viewer.HeadingScale[0];
            panel.Children.Add(title);
        }
        if (frontMatter.Byline.Count > 0 || frontMatter.Tags.Count > 0)
        {
            panel.Children.Add(FrontMatterByline(frontMatter, fontSize * SmallScale));
        }
        if (frontMatter.Fields.Count > 0)
        {
            var fields = FrontMatterFields(frontMatter, fontSize * FieldScale);
            panel.Children.Add(_viewer.IsPrintLayout ? fields : FrontMatterMore(fields, fontSize * SmallScale));
        }

        var border = Expose(new Border
        {
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(0, 0, 0, 12),
            Child = panel,
        }, AutomationControlType.Group);
        border.Bind(Border.BorderBrushProperty, _viewer.GetObservable(MarkdownViewer.RuleBrushProperty));
        return border;
    }

    private const double SmallScale = 0.85;
    private const double FieldScale = 0.9;

    /// <summary>The date and the authors, faded, then each tag as a label.</summary>
    private WrapPanel FrontMatterByline(FrontMatterNode frontMatter, double fontSize)
    {
        var row = new WrapPanel { ItemSpacing = 6, LineSpacing = 4 };
        if (frontMatter.Byline.Count > 0)
        {
            var byline = FrontMatterText(frontMatter, Output.ViewerMarkup.Byline(frontMatter.Byline));
            byline.FontSize = fontSize;
            byline.Opacity = FrontMatterFadedOpacity;
            byline.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(byline);
        }
        foreach (var tag in frontMatter.Tags)
        {
            var text = FrontMatterText(frontMatter, tag);
            text.FontSize = fontSize;
            text.TextWrapping = TextWrapping.NoWrap;
            var label = new Border
            {
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(8, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = text,
            };
            label.Bind(Border.BackgroundProperty, _viewer.GetObservable(MarkdownViewer.CodeBackgroundProperty));
            row.Children.Add(label);
        }
        return row;
    }

    /// <summary>The toggle that shows the other fields, as the reader left it the last time the text was shown.</summary>
    private Expander FrontMatterMore(Control fields, double fontSize)
    {
        var header = new TextBlock { FontSize = fontSize, Opacity = FrontMatterFadedOpacity };
        header.Bind(TextBlock.TextProperty, _viewer.GetObservable(MarkdownViewer.FrontMatterMoreLabelProperty));
        var expander = new Expander
        {
            Header = header,
            Content = fields,
            IsExpanded = _viewer.IsFrontMatterOpen,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
        };
        expander.Bind(global::Avalonia.Automation.AutomationProperties.NameProperty, _viewer.GetObservable(MarkdownViewer.FrontMatterMoreLabelProperty));
        expander.PropertyChanged += (_, change) =>
        {
            if (change.Property == Expander.IsExpandedProperty)
            {
                _viewer.IsFrontMatterOpen = expander.IsExpanded;
            }
        };
        return expander;
    }

    /// <summary>A grid of the keys, faded, and their values: text, a link, or the source of a nested value as code.</summary>
    private Grid FrontMatterFields(FrontMatterNode frontMatter, double fontSize)
    {
        var grid = new Grid { Margin = new Thickness(0, 4, 0, 0) };
        grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        grid.SetValue(TextElement.FontSizeProperty, fontSize);
        for (var row = 0; row < frontMatter.Fields.Count; row++)
        {
            var field = frontMatter.Fields[row];
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var key = FrontMatterText(frontMatter, field.Key);
            key.Opacity = FrontMatterFadedOpacity;
            key.Margin = new Thickness(0, row == 0 ? 0 : 2, 16, 0);
            Grid.SetRow(key, row);
            grid.Children.Add(key);

            Control value = field.Code is { } code ? FrontMatterCode(frontMatter, code) : Excluded(Text(field.Value));
            value.Margin = new Thickness(0, row == 0 ? 0 : 2, 0, 0);
            Grid.SetRow(value, row);
            Grid.SetColumn(value, 1);
            grid.Children.Add(value);
        }
        return grid;
    }

    /// <summary>The source of a nested value, in the code font on the code background, scrolling sideways when it is wide.</summary>
    private Border FrontMatterCode(FrontMatterNode frontMatter, string code)
    {
        var text = FrontMatterText(frontMatter, code);
        text.TextWrapping = TextWrapping.NoWrap;
        text.Bind(TextBlock.FontFamilyProperty, _viewer.GetObservable(MarkdownViewer.CodeFontFamilyProperty));
        var border = new Border
        {
            CornerRadius = new CornerRadius(3),
            Padding = new Thickness(6, 2),
            Child = _viewer.IsPrintLayout
                ? text
                : new ScrollViewer
                {
                    HorizontalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
                    VerticalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
                    Content = text,
                },
        };
        border.Bind(Border.BackgroundProperty, _viewer.GetObservable(MarkdownViewer.CodeBackgroundProperty));
        return border;
    }

    /// <summary>Text of the front matter, which can be selected and copied but is passed over by find, as in the Blazor viewer.</summary>
    private MarkdownTextBlock FrontMatterText(FrontMatterNode frontMatter, string text) =>
        Excluded(Text([new TextNode(frontMatter.Range, text)]));

    private static MarkdownTextBlock Excluded(MarkdownTextBlock text)
    {
        text.IsExcludedFromFind = true;
        return text;
    }
}

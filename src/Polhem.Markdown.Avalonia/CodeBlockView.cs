using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Polhem.Markdown.Highlighting;
using Polhem.Markdown.Model;
using Path = Avalonia.Controls.Shapes.Path;

namespace Polhem.Markdown.Avalonia;

/// <summary>
/// A code block: a header with the language, the host's own buttons and a copy button, and the code in a monospaced font that scrolls
/// sideways instead of wrapping. In a print layout (<see cref="MarkdownViewer.IsPrintLayout"/>) the header shows only the
/// language and the code wraps, as nothing can be pressed or scrolled on paper.
/// </summary>
internal sealed class CodeBlockView : Border
{
    private static readonly Geometry s_copyIcon = Geometry.Parse(
        "M8 2h9a2 2 0 0 1 2 2v11h-2V4H8V2zM5 6h9a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2zm0 2v12h9V8H5z");

    private static readonly Geometry s_doneIcon = Geometry.Parse("M9 16.2 4.8 12l-1.4 1.4L9 19 21 7l-1.4-1.4z");

    private readonly MarkdownViewer _viewer;
    private readonly MarkdownCodeBlock _block;
    private readonly Path _icon;
    private IDisposable? _resetTimer;

    public CodeBlockView(MarkdownViewer viewer, CodeBlockNode code)
    {
        _viewer = viewer;
        _block = new MarkdownCodeBlock(code.Code, code.Language);
        Code = code.Code;
        CornerRadius = new CornerRadius(4);
        Bind(BackgroundProperty, viewer.GetObservable(MarkdownViewer.CodeBackgroundProperty));

        var language = new TextBlock
        {
            Text = code.Language,
            Opacity = 0.7,
            FontSize = viewer.GetValue(TextElement.FontSizeProperty) * 0.85,
            VerticalAlignment = VerticalAlignment.Center,
        };

        _icon = new Path { Data = s_copyIcon, Width = 14, Height = 14, Stretch = Stretch.Uniform };
        _icon.Bind(Shape.FillProperty, viewer.GetObservable(TextElement.ForegroundProperty));
        CopyButton = new Button
        {
            Content = _icon,
            Padding = new Thickness(6, 4),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetName(CopyButton, viewer.CopyCodeLabel);
        ToolTip.SetTip(CopyButton, viewer.CopyCodeLabel);
        CopyButton.Click += async (_, _) => await CopyAsync();

        var header = new Grid { Margin = new Thickness(10, 2, 2, 0) };
        header.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        header.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        header.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        header.Children.Add(language);
        if (!viewer.IsPrintLayout)
        {
            Grid.SetColumn(ActionsPanel, 1);
            header.Children.Add(ActionsPanel);
            Grid.SetColumn(CopyButton, 2);
            header.Children.Add(CopyButton);
            UpdateActions();
        }

        // The gap around the code is the text's margin rather than the scroll viewer's padding. The scroll content
        // presenter leaves its padding out of the size it asks for but takes it off the room it gives the text, so
        // with padding the text got one line less than it needed and its last line was cut off.
        var body = new MarkdownTextBlock(viewer)
        {
            TextWrapping = viewer.IsPrintLayout ? TextWrapping.Wrap : TextWrapping.NoWrap,
            Margin = new Thickness(10, 0, 10, 8),
        };
        if (code.Tokens.Count == 0)
        {
            body.Text = code.Code;
        }
        else
        {
            body.Inlines = Highlighted(viewer, code);
        }
        body.Bind(TextBlock.FontFamilyProperty, viewer.GetObservable(MarkdownViewer.CodeFontFamilyProperty));
        Control text = viewer.IsPrintLayout ? body : new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = body,
        };

        var layout = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        layout.Children.Add(header);
        layout.Children.Add(text);
        Child = layout;
    }

    /// <summary>The code as runs: plain text between the tokens, and each token in its kind's brush.</summary>
    private static InlineCollection Highlighted(MarkdownViewer viewer, CodeBlockNode code)
    {
        var inlines = new InlineCollection();
        var position = 0;
        foreach (var token in code.Tokens)
        {
            if (token.Start > position)
            {
                inlines.Add(new Run(code.Code[position..token.Start]));
            }
            var run = new Run(code.Code.Substring(token.Start, token.Length));
            run.Bind(TextElement.ForegroundProperty, viewer.GetObservable(token.Kind switch
            {
                CodeTokenKind.Keyword => MarkdownViewer.CodeKeywordBrushProperty,
                CodeTokenKind.String => MarkdownViewer.CodeStringBrushProperty,
                CodeTokenKind.Comment => MarkdownViewer.CodeCommentBrushProperty,
                CodeTokenKind.Constant => MarkdownViewer.CodeConstantBrushProperty,
                CodeTokenKind.Tag => MarkdownViewer.CodeTagBrushProperty,
                _ => MarkdownViewer.CodePropertyBrushProperty,
            }));
            inlines.Add(run);
            position = token.End;
        }
        if (position < code.Code.Length)
        {
            inlines.Add(new Run(code.Code[position..]));
        }
        return inlines;
    }

    /// <summary>The code the copy button copies.</summary>
    public string Code { get; }

    public Button CopyButton { get; }

    /// <summary>The buttons of the host's actions shown on this block, before the copy button.</summary>
    internal StackPanel ActionsPanel { get; } = new()
    {
        Orientation = Orientation.Horizontal,
        VerticalAlignment = VerticalAlignment.Center,
    };

    /// <summary>
    /// Shows a button for each of the viewer's <see cref="MarkdownViewer.CodeBlockActions"/> whose
    /// <see cref="MarkdownCodeBlockAction.IsVisible"/> allows it on this block.
    /// </summary>
    internal void UpdateActions()
    {
        ActionsPanel.Children.Clear();
        foreach (var action in _viewer.CodeBlockActions ?? [])
        {
            if (action.IsShownOn(_block))
            {
                ActionsPanel.Children.Add(ActionButton(action));
            }
        }
    }

    private Button ActionButton(MarkdownCodeBlockAction action)
    {
        var button = new Button
        {
            Content = ActionContent(action),
            Padding = new Thickness(6, 4),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetName(button, action.Label);
        if (button.Content is Path)
        {
            ToolTip.SetTip(button, action.Label);
        }
        button.Click += async (_, _) => await action.InvokeAsync(_block);
        return button;
    }

    /// <summary>
    /// The action's icon, drawn as the copy button's is, or its label as text when it has no icon or the icon is not path
    /// data Avalonia can read.
    /// </summary>
    private Control ActionContent(MarkdownCodeBlockAction action)
    {
        if (action.IconPath is { } data && ParseIcon(data) is { } geometry)
        {
            var icon = new Path { Data = geometry, Width = 14, Height = 14, Stretch = Stretch.Uniform };
            icon.Bind(Shape.FillProperty, _viewer.GetObservable(TextElement.ForegroundProperty));
            return icon;
        }
        var label = new TextBlock
        {
            Text = action.Label,
            FontSize = _viewer.GetValue(TextElement.FontSizeProperty) * 0.85,
            VerticalAlignment = VerticalAlignment.Center,
        };
        label.Bind(TextBlock.ForegroundProperty, _viewer.GetObservable(TextElement.ForegroundProperty));
        return label;
    }

    private static Geometry? ParseIcon(string data)
    {
        try
        {
            return Geometry.Parse(data);
        }
        catch (FormatException)
        {
            return null;
        }
        catch (InvalidDataException)
        {
            // Avalonia's path parser reports an unknown command this way rather than as a format error.
            return null;
        }
    }

    /// <summary>Puts the code on the clipboard and shows a check mark on the button for a moment.</summary>
    internal async Task CopyAsync()
    {
        if (TopLevel.GetTopLevel(this)?.Clipboard is not { } clipboard)
        {
            return;
        }
        await clipboard.SetTextAsync(Code);

        _icon.Data = s_doneIcon;
        _resetTimer?.Dispose();
        _resetTimer = DispatcherTimer.RunOnce(() => _icon.Data = s_copyIcon, TimeSpan.FromSeconds(1.5));
    }
}

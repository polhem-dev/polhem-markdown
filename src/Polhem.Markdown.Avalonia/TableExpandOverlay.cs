using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Polhem.Markdown.Avalonia;

/// <summary>
/// A table too wide for the text, opened over the whole window on a sheet in the page's colors, where it scrolls both
/// ways. Escape, the close button or a click on the backdrop closes it (polhem-dev/polhem-markdown#157).
/// </summary>
internal sealed class TableExpandOverlay : Panel
{
    private readonly Border _sheet;
    private bool _pressedOnBackdrop;

    public TableExpandOverlay(MarkdownViewer viewer, Control grid)
    {
        Background = OverlayChrome.Backdrop;
        Focusable = true;
        ClipToBounds = true;

        // The overlay layer is outside the viewer, so the text takes the viewer's font and color from here.
        SetValue(TextElement.FontSizeProperty, viewer.GetValue(TextElement.FontSizeProperty));
        SetValue(TextElement.FontFamilyProperty, viewer.GetValue(TextElement.FontFamilyProperty));
        SetValue(TextElement.ForegroundProperty, viewer.GetValue(TextElement.ForegroundProperty));

        Scroller = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = grid,
        };
        _sheet = new Border
        {
            Background = SurfaceOf(viewer),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(16),
            Margin = new Thickness(SheetMargin, OverlayChrome.ButtonSize + 32, SheetMargin, SheetMargin),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            BoxShadow = new BoxShadows(new BoxShadow { OffsetY = 4, Blur = 24, Color = Color.FromArgb(0x50, 0, 0, 0) }),
            Child = Scroller,
        };
        Children.Add(_sheet);

        CloseButton = OverlayChrome.Button(OverlayChrome.CloseIconPath, OverlayChrome.CloseLabel);
        CloseButton.Click += (_, _) => Close();
        Children.Add(OverlayChrome.Toolbar(CloseButton));

        AutomationProperties.SetControlTypeOverride(this, AutomationControlType.Group);
        AutomationProperties.SetIsControlElementOverride(this, true);
    }

    private const double SheetMargin = 24;

    /// <summary>The scroll viewer around the table, which scrolls both ways.</summary>
    public ScrollViewer Scroller { get; }

    public Button CloseButton { get; }

    /// <summary>Occurs when the overlay closes; the viewer then takes it off the window.</summary>
    public event EventHandler? Closed;

    public void Close() => Closed?.Invoke(this, EventArgs.Empty);

    /// <summary>
    /// The background of the page the viewer is on: the nearest opaque solid background around it, or, when there is
    /// none, the one the reader's table of contents takes for the theme.
    /// </summary>
    private static IBrush SurfaceOf(MarkdownViewer viewer)
    {
        foreach (var visual in viewer.GetSelfAndVisualAncestors())
        {
            var background = visual switch
            {
                Panel panel => panel.Background,
                Border border => border.Background,
                TemplatedControl control => control.Background,
                _ => null,
            };
            if (background is ISolidColorBrush { Color.A: 0xFF, Opacity: >= 1 } solid)
            {
                return solid;
            }
        }
        return new SolidColorBrush(viewer.IsDarkTheme ? Color.FromRgb(0x1E, 0x1E, 0x1E) : Color.FromRgb(0xFD, 0xFD, 0xFD));
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        base.MeasureOverride(availableSize);

        // The overlay layer is a canvas, which gives a child the size it asks for; this one asks for all of it.
        return availableSize;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Close();
            e.Handled = true;
            return;
        }
        base.OnKeyDown(e);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        _pressedOnBackdrop = ReferenceEquals(e.Source, this) && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);

        // A click on the backdrop closes the table, as a click on a browser's backdrop does; a press that began on the
        // table, as when selecting its text, and ended outside it does not.
        if (_pressedOnBackdrop && ReferenceEquals(e.Source, this))
        {
            Close();
        }
        _pressedOnBackdrop = false;
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new ControlAutomationPeer(this);
}

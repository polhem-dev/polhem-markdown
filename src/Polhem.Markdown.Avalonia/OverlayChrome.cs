using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Path = Avalonia.Controls.Shapes.Path;

namespace Polhem.Markdown.Avalonia;

/// <summary>
/// The look shared by what the viewer opens over the window, an image at full size and a table too wide for the text,
/// and by the button that opens a table: a dark backdrop, and round buttons on a dark pill with white icons, drawn by
/// the viewer instead of the theme so they look the same in any application.
/// </summary>
internal static class OverlayChrome
{
    // NOTE: The icons are drawn on a 20 by 20 grid, unscaled, so their strokes keep one width. The Blazor viewer draws
    // the same paths, in MarkdownRenderTree.Images.cs and MarkdownRenderTree.cs.
    public const string CloseIconPath = "M5.5 5.5 14.5 14.5M14.5 5.5 5.5 14.5";
    public const string ExpandIconPath = "M11.5 4.5h4v4M15.5 4.5 11 9M8.5 15.5h-4v-4M4.5 15.5 9 11";

    /// <summary>The accessible name and tooltip of the close button.</summary>
    public const string CloseLabel = "Close";

    private const double IconSize = 20;
    public const double ButtonSize = 36;

    public static readonly IBrush Backdrop = new SolidColorBrush(Color.FromArgb(0xE6, 0x10, 0x10, 0x10));

    // A dark pill with a faint edge shows over a light image or table as over the dark backdrop.
    private static readonly IBrush s_toolbarBrush = new SolidColorBrush(Color.FromArgb(0xC7, 0x20, 0x20, 0x20));
    private static readonly IBrush s_toolbarEdge = new SolidColorBrush(Color.FromArgb(0x24, 0xFF, 0xFF, 0xFF));
    private static readonly IBrush s_hoverBrush = new SolidColorBrush(Color.FromArgb(0x33, 0xFF, 0xFF, 0xFF));
    private static readonly IBrush s_pressedBrush = new SolidColorBrush(Color.FromArgb(0x4D, 0xFF, 0xFF, 0xFF));
    private static readonly IBrush s_floatingHoverBrush = new SolidColorBrush(Color.FromArgb(0xE6, 0x38, 0x38, 0x38));

    /// <summary>The pill at the top right of an overlay that holds its buttons.</summary>
    public static Border Toolbar(params Control[] buttons)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
        panel.Children.AddRange(buttons);
        var toolbar = new Border
        {
            Background = s_toolbarBrush,
            BorderBrush = s_toolbarEdge,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(ButtonSize / 2 + 5),
            Padding = new Thickness(4),
            Margin = new Thickness(16),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Child = panel,
        };

        // A press between the buttons is the toolbar's, never a drag or a click on the backdrop.
        toolbar.PointerPressed += (_, e) => e.Handled = true;
        return toolbar;
    }

    /// <summary>A round button of an overlay's toolbar: a white icon, and a light disc under the pointer.</summary>
    public static Button Button(string icon, string label) =>
        ChromeButton(icon, label, ButtonSize, new CornerRadius(ButtonSize / 2), Brushes.Transparent, null, s_hoverBrush, s_pressedBrush);

    /// <summary>
    /// A small button that floats over the text, as the one that opens a table: the toolbar's dark pill with its faint
    /// edge, so it shows on a light or a dark page and over the table under it.
    /// </summary>
    public static Button FloatingButton(string icon, string label, double size) =>
        ChromeButton(icon, label, size, new CornerRadius(6), s_toolbarBrush, s_toolbarEdge, s_floatingHoverBrush, s_floatingHoverBrush);

    private static Button ChromeButton(
        string icon, string label, double size, CornerRadius corners, IBrush rest, IBrush? edge, IBrush hover, IBrush pressed)
    {
        var frame = new Border
        {
            Width = size,
            Height = size,
            CornerRadius = corners,
            Background = rest,
            BorderBrush = edge,
            BorderThickness = edge is null ? default : new Thickness(1),
            Child = new Path
            {
                Data = Geometry.Parse(icon),
                Width = IconSize,
                Height = IconSize,
                Stretch = Stretch.None,
                Stroke = Brushes.White,
                StrokeThickness = 1.75,
                StrokeLineCap = PenLineCap.Round,
                StrokeJoin = PenLineJoin.Round,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };
        var button = new Button
        {
            Template = new FuncControlTemplate<Button>((_, _) => frame),
            Cursor = new Cursor(StandardCursorType.Hand),
        };
        void Paint()
        {
            if (button.IsPressed)
            {
                frame.Background = pressed;
            }
            else
            {
                frame.Background = button.IsPointerOver ? hover : rest;
            }
        }
        button.PropertyChanged += (_, e) =>
        {
            if (e.Property == InputElement.IsPointerOverProperty || e.Property == global::Avalonia.Controls.Button.IsPressedProperty)
            {
                Paint();
            }
        };
        AutomationProperties.SetName(button, label);
        ToolTip.SetTip(button, label);
        return button;
    }
}

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Media.Imaging;
using Polhem.Markdown.Avalonia.Images;

namespace Polhem.Markdown.Avalonia;

// The context menu of an image, to copy and save it (polhem-dev/polhem-markdown#235).
public partial class MarkdownViewer
{
    /// <summary>Defines the <see cref="CopyImageLabel"/> property.</summary>
    public static readonly StyledProperty<string> CopyImageLabelProperty =
        AvaloniaProperty.Register<MarkdownViewer, string>(nameof(CopyImageLabel), "Copy image");

    /// <summary>Defines the <see cref="SaveImageLabel"/> property.</summary>
    public static readonly StyledProperty<string> SaveImageLabelProperty =
        AvaloniaProperty.Register<MarkdownViewer, string>(nameof(SaveImageLabel), "Save image…");

    /// <summary>
    /// Gets or sets the label of the item of an image's context menu that puts the image on the clipboard. Set it to
    /// translate the label.
    /// </summary>
    public string CopyImageLabel
    {
        get => GetValue(CopyImageLabelProperty);
        set => SetValue(CopyImageLabelProperty, value);
    }

    /// <summary>
    /// Gets or sets the label of the item of an image's context menu that saves the image, as the save button of an image
    /// opened at full size does. Set it to translate the label.
    /// </summary>
    public string SaveImageLabel
    {
        get => GetValue(SaveImageLabelProperty);
        set => SetValue(SaveImageLabelProperty, value);
    }

    /// <summary>
    /// Whether the clipboard can take an image. Avalonia.Browser 12.0 writes no image format to the browser's clipboard,
    /// and this package supports that version, so the menu leaves the item out in a browser rather than offer a copy that
    /// may put nothing on the clipboard.
    /// </summary>
    private static readonly bool s_canCopyImages = !OperatingSystem.IsBrowser();

    /// <summary>The menu of an image while it is open, for tests.</summary>
    internal MenuFlyout? ImageMenu { get; private set; }

    /// <summary>
    /// Opens the menu of <paramref name="view"/> over <paramref name="text"/>, the text it sits in: copy it, where the
    /// clipboard takes images, and save it.
    /// </summary>
    /// <remarks>
    /// NOTE: the menu is placed on the text rather than on the image, because a text block takes its embedded controls
    /// out of the visual tree and puts them back each time it is arranged, which would close a menu placed on the image.
    /// </remarks>
    internal void ShowImageMenu(ImageView view, Control text, bool atPointer)
    {
        var copy = new MenuItem { Header = CopyImageLabel, IsVisible = s_canCopyImages };
        copy.Click += (_, _) => _ = CopyImageAsync(view);
        var save = new MenuItem { Header = SaveImageLabel };
        save.Click += (_, _) => _ = SaveImageAsync(view.Source, view.AlternativeText, view);
        var menu = new MenuFlyout { Items = { copy, save } };
        menu.Closed += (_, _) =>
        {
            if (ImageMenu == menu)
            {
                ImageMenu = null;
            }
        };
        ImageMenu = menu;
        menu.ShowAt(text, showAtPointer: atPointer);
    }

    /// <summary>Puts the image <paramref name="view"/> shows on the clipboard, as the pixels it was decoded to.</summary>
    internal async Task CopyImageAsync(ImageView view)
    {
        if (view.Decoded?.Image is Bitmap bitmap && TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard)
        {
            await clipboard.SetBitmapAsync(bitmap);
        }
    }
}

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Polhem.Markdown.Avalonia.Images;
using static Polhem.Markdown.Avalonia.UnitTests.ViewerHost;

namespace Polhem.Markdown.Avalonia.UnitTests;

/// <summary>The context menu of an image, to copy and save it (polhem-dev/polhem-markdown#235).</summary>
[Collection(HeadlessCollection.Name)]
public class ImageMenuTests(HeadlessSession session)
{
    private const string Picture = "Before ![a chart](https://example.org/chart.png) after.";

    private static async Task<(Window Window, MarkdownViewer Viewer, ImageView Image)> ShowLoaded(
        string markdown, Func<Uri, CancellationToken, Task<Stream?>>? loader = null)
    {
        var viewer = new MarkdownViewer
        {
            ImageLoader = loader ?? TestImages.Serve(TestImages.Png(40, 30)),
            Markdown = markdown,
        };
        var window = new Window { Width = 600, Height = 800, Content = viewer };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var image = Descendants<ImageView>(viewer).First();
        await image.Shown.ConfigureAwait(ConfigureAwaitOptions.ContinueOnCapturedContext);
        Dispatcher.UIThread.RunJobs();
        return (window, viewer, image);
    }

    private static void RightClick(Window window, Control control)
    {
        var point = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;
        window.MouseDown(point, MouseButton.Right);
        window.MouseUp(point, MouseButton.Right);
        Dispatcher.UIThread.RunJobs();
    }

    private static MenuItem[] VisibleItems(MenuFlyout menu) =>
        menu.Items.OfType<MenuItem>().Where(item => item.IsVisible).ToArray();

    [Fact(DisplayName = "A right click on an image opens its own menu, with the labels the host set")]
    public Task RightClick_OpensImageMenu() => session.RunAsync(async () =>
    {
        var (window, viewer, image) = await ShowLoaded(Picture);
        viewer.CopyImageLabel = "Bild kopieren";
        viewer.SaveImageLabel = "Bild speichern…";

        RightClick(window, image);

        var menu = Assert.IsType<MenuFlyout>(viewer.ImageMenu);
        Assert.True(menu.IsOpen);
        var text = Descendants<MarkdownTextBlock>(viewer).First();
        Assert.NotNull(text.ContextFlyout);
        Assert.False(text.ContextFlyout.IsOpen);
        Assert.Equal(["Bild kopieren", "Bild speichern…"], VisibleItems(menu).Select(item => item.Header));
        menu.Hide();
        Dispatcher.UIThread.RunJobs();
        Assert.Null(viewer.ImageMenu);
    });

    [Fact(DisplayName = "Copy image puts the image's pixels on the clipboard")]
    public Task Copy_PutsBitmapOnClipboard() => session.RunAsync(async () =>
    {
        var (window, viewer, image) = await ShowLoaded(Picture);
        await window.Clipboard!.SetTextAsync("before");
        RightClick(window, image);
        var menu = viewer.ImageMenu!;

        VisibleItems(menu)[0].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        using var copied = await window.Clipboard!.TryGetBitmapAsync();
        Assert.NotNull(copied);
        Assert.Equal(new PixelSize(40, 30), copied.PixelSize);
        menu.Hide();
    });

    [Fact(DisplayName = "Save image raises the save event for the image, as the zoom overlay's save button does")]
    public Task Save_RaisesEvent() => session.RunAsync(async () =>
    {
        var (window, viewer, image) = await ShowLoaded(Picture);
        var requested = new List<(Uri, string)>();
        viewer.ImageSaveRequested += (_, e) =>
        {
            requested.Add((e.Uri, e.AlternativeText));
            e.Handled = true;
        };
        RightClick(window, image);
        var menu = viewer.ImageMenu!;

        VisibleItems(menu)[1].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Assert.Equal([(new Uri("https://example.org/chart.png"), "a chart")], requested);
        menu.Hide();
    });

    [Fact(DisplayName = "An image inside a link has the same menu")]
    public Task Link_HasMenu() => session.RunAsync(async () =>
    {
        var (window, viewer, image) = await ShowLoaded("[![a chart](https://example.org/chart.png)](https://example.org)");
        var links = 0;
        viewer.LinkActivated += (_, e) =>
        {
            links++;
            e.Handled = true;
        };

        RightClick(window, image);

        Assert.True(viewer.ImageMenu?.IsOpen);
        Assert.Equal(0, links);
        viewer.ImageMenu!.Hide();
    });

    [Fact(DisplayName = "An image that cannot be loaded has no menu of its own")]
    public Task NotLoaded_NoMenu() => session.RunAsync(async () =>
    {
        var (window, viewer, image) = await ShowLoaded(Picture, (_, _) => Task.FromResult<Stream?>(null));

        RightClick(window, image);

        Assert.Null(image.LoadedImage);
        Assert.Null(viewer.ImageMenu);
    });

    [Fact(DisplayName = "A right click on the text beside an image opens no image menu")]
    public Task RightClickOnText_NoImageMenu() => session.RunAsync(async () =>
    {
        var (window, viewer, _) = await ShowLoaded(Picture);
        var text = Descendants<MarkdownTextBlock>(viewer).First();

        window.MouseDown(text.TranslatePoint(new Point(4, 4), window)!.Value, MouseButton.Right);
        window.MouseUp(text.TranslatePoint(new Point(4, 4), window)!.Value, MouseButton.Right);
        Dispatcher.UIThread.RunJobs();

        Assert.Null(viewer.ImageMenu);
        Assert.True(text.ContextFlyout?.IsOpen);
        text.ContextFlyout!.Hide();
    });

    [Fact(DisplayName = "The context key on an image that has the focus opens its menu")]
    public Task ContextKey_OnFocusedImage_OpensMenu() => session.RunAsync(async () =>
    {
        var (_, viewer, image) = await ShowLoaded(Picture);
        viewer.ZoomImages = true;
        image = Descendants<ImageView>(viewer).First();
        await image.Shown.ConfigureAwait(ConfigureAwaitOptions.ContinueOnCapturedContext);
        Dispatcher.UIThread.RunJobs();

        image.RaiseEvent(new ContextRequestedEventArgs());
        Dispatcher.UIThread.RunJobs();

        Assert.True(viewer.ImageMenu?.IsOpen);
        viewer.ImageMenu!.Hide();
    });
}

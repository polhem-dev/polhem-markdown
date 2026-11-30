using System.Net;
using Avalonia.Controls;
using Avalonia.Threading;
using Polhem.Markdown.Avalonia.Images;
using static Polhem.Markdown.Avalonia.UnitTests.TestImages;
using static Polhem.Markdown.Avalonia.UnitTests.ViewerHost;

namespace Polhem.Markdown.Avalonia.UnitTests;

/// <summary>
/// A host holds back images by address with <see cref="MarkdownViewer.ImageRequestFilter"/>, learns which from
/// <see cref="MarkdownViewer.HeldBackImages"/>, and loads them later with <see cref="MarkdownViewer.ReloadHeldBackImages"/>.
/// </summary>
[Collection(HeadlessCollection.Name)]
public class HeldBackImageTests(HeadlessSession session)
{
    private const string Same = "https://docs.example.com/a.png";
    private const string Other = "https://tracker.example/b.png";
    private const string Text = $"Same ![same]({Same}) and other ![other]({Other}).";

    /// <summary>Answers from a table of address to redirect target, or with a PNG, and records each request.</summary>
    private sealed class FakeServer(Dictionary<string, string> redirects) : HttpMessageHandler
    {
        private readonly byte[] _png = Png(6, 6);

        public List<string> Requested { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var address = request.RequestUri!.AbsoluteUri;
            lock (Requested)
            {
                Requested.Add(address);
            }
            var response = redirects.TryGetValue(address, out var target)
                ? new HttpResponseMessage(HttpStatusCode.Found) { Headers = { Location = new Uri(target) } }
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(_png) };
            return Task.FromResult(response);
        }
    }

    private static async Task AllShown(MarkdownViewer viewer)
    {
        foreach (var view in Descendants<ImageView>(viewer).ToList())
        {
            await view.Shown.ConfigureAwait(ConfigureAwaitOptions.ContinueOnCapturedContext);
        }
    }

    private static ImageView View(MarkdownViewer viewer, string source) =>
        Descendants<ImageView>(viewer).Single(view => view.Source == new Uri(source));

    /// <summary>A viewer with a filter that allows the document's own host, or every host once <c>allowAll</c> is set.</summary>
    private static (MarkdownViewer Viewer, List<Uri> Calls, List<int> Changes, Func<bool> AllowAll) ShowFiltered(string markdown)
    {
        var calls = new List<Uri>();
        var allowAll = false;
        var viewer = new MarkdownViewer
        {
            ImageLoader = Serve(Png(4, 4), calls),
            ImageRequestFilter = source => allowAll || source.Host == "docs.example.com",
        };
        var changes = new List<int>();
        viewer.HeldBackImagesChanged += (_, _) => changes.Add(viewer.HeldBackImages.Count);
        viewer.Markdown = markdown;
        var window = new Window { Width = 600, Height = 800, Content = viewer };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (viewer, calls, changes, () => allowAll = true);
    }

    [Fact(DisplayName = "An image the filter refuses shows its alternative text, is never requested, and is listed as held back")]
    public Task Filter_Refuses_HoldsBack() => session.RunAsync(async () =>
    {
        var (viewer, calls, changes, _) = ShowFiltered(Text);
        await AllShown(viewer);

        lock (calls)
        {
            Assert.Equal([new Uri(Same)], calls);
        }
        Assert.NotNull(View(viewer, Same).LoadedImage);
        Assert.Equal("other", Assert.IsType<TextBlock>(View(viewer, Other).Child).Text);
        Assert.Equal([new Uri(Other)], viewer.HeldBackImages);
        Assert.Equal([1], changes);
    });

    [Fact(DisplayName = "Reloading loads the images held back, and does not fetch again or rebuild those already shown")]
    public Task Reload_LoadsHeldBack_KeepsShown() => session.RunAsync(async () =>
    {
        var (viewer, calls, changes, allowAll) = ShowFiltered($"![same]({Same})\n\n![other]({Other})");
        await AllShown(viewer);
        var shownBlock = Blocks(viewer).First();

        allowAll();
        viewer.ReloadHeldBackImages();
        Dispatcher.UIThread.RunJobs();
        await AllShown(viewer);

        lock (calls)
        {
            Assert.Equal([new Uri(Same), new Uri(Other)], calls);
        }
        Assert.NotNull(View(viewer, Other).LoadedImage);
        Assert.Same(shownBlock, Blocks(viewer).First());
        Assert.Empty(viewer.HeldBackImages);
        Assert.Equal([1, 0], changes);
        Assert.Equal(1, viewer.LastBuiltBlockCount);
    });

    [Fact(DisplayName = "Reloading while the filter still refuses keeps the image held back, and reports no change")]
    public Task Reload_StillRefused_Unchanged() => session.RunAsync(async () =>
    {
        var (viewer, calls, changes, _) = ShowFiltered(Text);
        await AllShown(viewer);

        viewer.ReloadHeldBackImages();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal([new Uri(Other)], viewer.HeldBackImages);
        Assert.Equal([1], changes);
        lock (calls)
        {
            Assert.Equal([new Uri(Same)], calls);
        }
    });

    [Fact(DisplayName = "An image held back that the text no longer shows leaves the list")]
    public Task TextChanges_HeldBackForgotten() => session.RunAsync(async () =>
    {
        var (viewer, _, changes, _) = ShowFiltered(Text);
        await AllShown(viewer);

        viewer.Markdown = $"Only ![same]({Same}).";
        Dispatcher.UIThread.RunJobs();

        Assert.Empty(viewer.HeldBackImages);
        Assert.Equal([1, 0], changes);
    });

    [Fact(DisplayName = "The filter is not asked for an image the options already refuse")]
    public Task OptionsRefuse_FilterNotAsked() => session.RunAsync(() =>
    {
        var asked = new List<Uri>();
        var options = new MarkdownOptions();
        options.AllowedImageHosts.Add("docs.example.com");
        var viewer = new MarkdownViewer
        {
            ImageLoader = NoImages,
            Options = options,
            ImageRequestFilter = source =>
            {
                asked.Add(source);
                return true;
            },
            Markdown = Text,
        };
        var window = new Window { Content = viewer };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal([new Uri(Same)], asked);
        Assert.Empty(viewer.HeldBackImages);
        return Task.CompletedTask;
    });

    [Fact(DisplayName = "With the viewer's own loader, a redirect the filter refuses holds the image back without asking that host, and a reload follows it once allowed")]
    public Task Redirect_FilterRefuses_HeldBackThenReloaded() => session.RunAsync(async () =>
    {
        var server = new FakeServer(new() { [Same] = Other });
        var previous = ImageSources.Http;
        ImageSources.Http = new HttpClient(server);
        try
        {
            var allowAll = false;
            var asked = new List<Uri>();
            var viewer = new MarkdownViewer
            {
                ImageRequestFilter = source =>
                {
                    Assert.True(Dispatcher.UIThread.CheckAccess());
                    asked.Add(source);
                    return allowAll || source.Host == "docs.example.com";
                },
            };
            var changed = new TaskCompletionSource();
            viewer.HeldBackImagesChanged += (_, _) => changed.TrySetResult();
            viewer.Markdown = $"![same]({Same})";
            var window = new Window { Content = viewer };
            window.Show();
            Dispatcher.UIThread.RunJobs();

            await changed.Task.WaitAsync(TimeSpan.FromSeconds(10));
            await AllShown(viewer);

            Assert.Equal([new Uri(Same)], viewer.HeldBackImages);
            // The target is asked again once held back, in case the user agreed while the answer was on its way.
            Assert.Equal([new Uri(Same), new Uri(Other), new Uri(Other)], asked);
            Assert.Null(View(viewer, Same).LoadedImage);
            lock (server.Requested)
            {
                Assert.Equal([Same], server.Requested);
            }

            allowAll = true;
            viewer.ReloadHeldBackImages();
            Dispatcher.UIThread.RunJobs();
            await AllShown(viewer);

            Assert.NotNull(View(viewer, Same).LoadedImage);
            Assert.Empty(viewer.HeldBackImages);
            lock (server.Requested)
            {
                Assert.Equal([Same, Same, Other], server.Requested);
            }
        }
        finally
        {
            ImageSources.Http = previous;
        }
    });

    [Fact(DisplayName = "Without a filter, a redirect to another allowed host is followed as before")]
    public Task Redirect_NoFilter_Followed() => session.RunAsync(async () =>
    {
        var server = new FakeServer(new() { [Same] = Other });
        var previous = ImageSources.Http;
        ImageSources.Http = new HttpClient(server);
        try
        {
            var viewer = new MarkdownViewer { Markdown = $"![same]({Same})" };
            var window = new Window { Content = viewer };
            window.Show();
            Dispatcher.UIThread.RunJobs();
            await AllShown(viewer);

            Assert.NotNull(View(viewer, Same).LoadedImage);
            Assert.Empty(viewer.HeldBackImages);
        }
        finally
        {
            ImageSources.Http = previous;
        }
    });
    [Fact(DisplayName = "A redirect is put to the filter as it is when the redirect is met, not when the load started")]
    public Task Consent_UsesCurrentFilter() => session.RunAsync(async () =>
    {
        var viewer = new MarkdownViewer { ImageRequestFilter = _ => true };
        var consent = viewer.ImageRequestConsent();

        viewer.ImageRequestFilter = source => source.Host == "docs.example.com";

        Assert.False(await consent(new Uri(Other)));
        Assert.True(await consent(new Uri(Same)));
        viewer.ImageRequestFilter = null;
        Assert.True(await consent(new Uri(Other)));
    });

    [Fact(DisplayName = "Saving an image the filter now refuses fetches nothing and saves nothing")]
    public Task Save_FilterRefuses_NothingFetched() => session.RunAsync(async () =>
    {
        var (viewer, calls, _, _) = ShowFiltered($"![same]({Same})");
        await AllShown(viewer);
        var opened = false;
        viewer.SaveTarget = _ =>
        {
            opened = true;
            return Task.FromResult<Stream?>(new MemoryStream());
        };
        viewer.ImageRequestFilter = _ => false;

        await viewer.SaveImageAsync(new Uri(Same), "same", viewer);

        Assert.False(opened);
        lock (calls)
        {
            Assert.Equal([new Uri(Same)], calls);
        }
    });

    [Fact(DisplayName = "A handler that sets the text again when images are held back leaves the viewer showing the new text")]
    public Task Handler_SetsText_Reentrant() => session.RunAsync(async () =>
    {
        var (viewer, _, _, _) = ShowFiltered($"![same]({Same})");
        await AllShown(viewer);
        viewer.HeldBackImagesChanged += (_, _) =>
        {
            if (viewer.HeldBackImages.Count > 0)
            {
                viewer.Markdown = "Replaced.";
            }
        };

        viewer.Markdown = $"![other]({Other})";
        Dispatcher.UIThread.RunJobs();

        Assert.Empty(viewer.HeldBackImages);
        Assert.Empty(Descendants<ImageView>(viewer));
        Assert.Single(Blocks(viewer));
    });
}

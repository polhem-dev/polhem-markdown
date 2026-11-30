using System.Net;
using System.Text;
using Avalonia.Controls;
using Avalonia.Threading;
using Polhem.Markdown.Avalonia.Images;
using static Polhem.Markdown.Avalonia.UnitTests.ViewerHost;

namespace Polhem.Markdown.Avalonia.UnitTests;

/// <summary>
/// SVG from a default trusted host, loaded by the viewer's own loader: drawn when it comes from that host, and not when a
/// redirect takes it to a host that is not trusted. These replace the loader's client, so they run in the headless
/// collection, one at a time, and put it back.
/// </summary>
[Collection(HeadlessCollection.Name)]
public class SvgTrustedHostLoaderTests(HeadlessSession session)
{
    private const string SonarBadge = "https://sonarcloud.io/api/project_badges/measure?project=o_r&metric=bugs";

    private static readonly byte[] s_badge = Encoding.UTF8.GetBytes(
        "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"78\" height=\"20\"><rect width=\"78\" height=\"20\" fill=\"#0a0\"/></svg>");

    /// <summary>Answers from a table of address to redirect target, or with an SVG badge, and records each request.</summary>
    private sealed class FakeServer(Dictionary<string, string> redirects) : HttpMessageHandler
    {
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
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(s_badge) };
            return Task.FromResult(response);
        }
    }

    /// <summary>Shows <paramref name="source"/> with the viewer's own loader, served by a fake server, and waits for it.</summary>
    private static async Task<(ImageView View, FakeServer Server)> LoadOwn(string source, Dictionary<string, string> redirects)
    {
        var server = new FakeServer(redirects);
        var previous = ImageSources.Http;
        ImageSources.Http = new HttpClient(server);
        try
        {
            var viewer = new MarkdownViewer { Markdown = $"![badge]({source})" };
            var window = new Window { Width = 600, Height = 800, Content = viewer };
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var view = Descendants<ImageView>(viewer).Single();
            await view.Shown.ConfigureAwait(ConfigureAwaitOptions.ContinueOnCapturedContext);
            return (view, server);
        }
        finally
        {
            ImageSources.Http = previous;
        }
    }

    [Fact(DisplayName = "A SonarCloud badge is drawn by default")]
    public Task SonarCloudBadge_Drawn() => session.RunAsync(async () =>
    {
        var (view, server) = await LoadOwn(SonarBadge, []);

        Assert.NotNull(view.LoadedImage);
        Assert.Equal([SonarBadge], server.Requested);
    });

    [Fact(DisplayName = "A SonarCloud badge that redirects to a host not trusted is fetched but not drawn")]
    public Task SonarCloudBadge_RedirectToUntrustedHost_NotDrawn() => session.RunAsync(async () =>
    {
        const string Target = "https://raw.githubusercontent.com/someone/repo/main/x.svg";

        var (view, server) = await LoadOwn(SonarBadge, new() { [SonarBadge] = Target });

        Assert.Null(view.LoadedImage);
        Assert.Equal([SonarBadge, Target], server.Requested);
    });

    [Fact(DisplayName = "A SonarCloud badge that redirects to another trusted host is drawn")]
    public Task SonarCloudBadge_RedirectToTrustedHost_Drawn() => session.RunAsync(async () =>
    {
        const string Target = "https://img.shields.io/badge/bugs-0-green";

        var (view, _) = await LoadOwn(SonarBadge, new() { [SonarBadge] = Target });

        Assert.NotNull(view.LoadedImage);
    });
}

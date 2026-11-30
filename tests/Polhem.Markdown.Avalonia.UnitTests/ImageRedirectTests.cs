using System.Net;
using Polhem.Markdown.Avalonia.Images;

namespace Polhem.Markdown.Avalonia.UnitTests;

/// <summary>
/// The viewer's own loader follows a redirect only to an address the options allow. These replace the loader's client,
/// so they run in the headless collection, one at a time, and put it back.
/// </summary>
[Collection(HeadlessCollection.Name)]
public class ImageRedirectTests
{
    /// <summary>Answers from a table of address to redirect target, or with a PNG's first bytes, and records each request.</summary>
    private sealed class FakeServer(Dictionary<string, string> redirects) : HttpMessageHandler
    {
        public List<string> Requested { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var address = request.RequestUri!.AbsoluteUri;
            Requested.Add(address);
            var response = redirects.TryGetValue(address, out var target)
                ? new HttpResponseMessage(HttpStatusCode.Found) { Headers = { Location = new Uri(target, UriKind.RelativeOrAbsolute) } }
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([0x89, 0x50, 0x4E, 0x47]) };
            return Task.FromResult(response);
        }
    }

    private static async Task<(Stream? Data, FakeServer Server)> FetchAsync(
        string source, Dictionary<string, string> redirects, params string[] hosts)
    {
        var server = new FakeServer(redirects);
        var previous = ImageSources.Http;
        ImageSources.Http = new HttpClient(server);
        try
        {
            var viewer = new MarkdownViewer { Options = new MarkdownOptions() };
            foreach (var host in hosts)
            {
                viewer.Options.AllowedImageHosts.Add(host);
            }
            var (data, _, _) = await ImageSources.FetchAsync(new Uri(source), viewer.ImageAddressPolicy(), null, CancellationToken.None);
            return (data, server);
        }
        finally
        {
            ImageSources.Http = previous;
        }
    }

    [Fact(DisplayName = "A redirect from an allowed host to another host is not followed, and that host is never asked")]
    public async Task Redirect_ToOtherHost_NotFollowed()
    {
        var (data, server) = await FetchAsync("https://docs.example.com/a.png",
            new() { ["https://docs.example.com/a.png"] = "https://attacker.example/x?d=secret" }, "docs.example.com");

        Assert.Null(data);
        Assert.Equal(["https://docs.example.com/a.png"], server.Requested);
    }

    [Fact(DisplayName = "A redirect to an allowed host, relative ones included, is followed")]
    public async Task Redirect_ToAllowedHost_Followed()
    {
        var (data, server) = await FetchAsync("https://docs.example.com/a.png",
            new()
            {
                ["https://docs.example.com/a.png"] = "/b.png",
                ["https://docs.example.com/b.png"] = "https://img.cdn.example.com/c.png",
            },
            "docs.example.com", "*.cdn.example.com");

        Assert.NotNull(data);
        Assert.Equal("https://img.cdn.example.com/c.png", server.Requested[^1]);
    }

    [Fact(DisplayName = "With no hosts listed, a redirect to any https host is followed, as before")]
    public async Task NoHosts_RedirectAnywhere_Followed()
    {
        var (data, _) = await FetchAsync("https://docs.example.com/a.png",
            new() { ["https://docs.example.com/a.png"] = "https://elsewhere.example/a.png" });

        Assert.NotNull(data);
    }

    [Fact(DisplayName = "A redirect to a scheme the options do not allow, or from https to http, is not followed")]
    public async Task Redirect_ToDisallowedScheme_NotFollowed()
    {
        var (toHttp, server) = await FetchAsync("https://docs.example.com/a.png",
            new() { ["https://docs.example.com/a.png"] = "http://docs.example.com/a.png" });
        var (toFile, _) = await FetchAsync("https://docs.example.com/a.png",
            new() { ["https://docs.example.com/a.png"] = "file:///etc/passwd" });

        Assert.Null(toHttp);
        Assert.Single(server.Requested);
        Assert.Null(toFile);
    }

    [Fact(DisplayName = "A redirect loop is given up after ten redirects")]
    public async Task RedirectLoop_GivenUp()
    {
        var (data, server) = await FetchAsync("https://docs.example.com/a.png",
            new() { ["https://docs.example.com/a.png"] = "https://docs.example.com/a.png" });

        Assert.Null(data);
        Assert.Equal(11, server.Requested.Count);
    }
}

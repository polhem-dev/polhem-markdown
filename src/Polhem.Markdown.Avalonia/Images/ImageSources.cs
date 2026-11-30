namespace Polhem.Markdown.Avalonia.Images;

/// <summary>
/// The viewer's own image loader: <c>http</c> and <c>https</c> over a shared <see cref="HttpClient"/>, <c>file</c> from the
/// file system. Which addresses reach it at all is decided by <see cref="MarkdownOptions.AllowedImageSchemes"/> and
/// <see cref="MarkdownOptions.AllowedImageHosts"/>, and it follows a redirect only to an address they allow.
/// </summary>
internal static class ImageSources
{
    /// <summary>The most bytes an image may have; a larger one shows its alternative text.</summary>
    public const int MaxBytes = 10 * 1024 * 1024;

    /// <summary>The most redirects followed for one image, as many as <see cref="HttpClient"/> follows by default.</summary>
    private const int MaxRedirects = 50;

    // NOTE: redirects are followed here rather than by the handler, so each address is checked before it is requested.
    private static readonly HttpClient s_http = new(new SocketsHttpHandler { AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromSeconds(20),
    };

    /// <summary>The client the loader uses, which tests replace to answer without a network.</summary>
    internal static HttpClient Http { get; set; } = s_http;

    /// <summary>
    /// The image's bytes and the address they finally came from, after any redirect, which decides whether an SVG among
    /// them is trusted. A redirect is followed only to an address <paramref name="allowed"/> accepts, and not from
    /// <c>https</c> to <c>http</c>; otherwise there are no bytes.
    /// </summary>
    public static async Task<(Stream? Data, Uri Final)> FetchAsync(Uri source, Func<Uri, bool> allowed, CancellationToken cancellationToken)
    {
        switch (source.Scheme)
        {
            case "http" or "https":
                return await FetchHttpAsync(source, allowed, cancellationToken).ConfigureAwait(false);
            // NOTE: a file URI with a host is a network share. On Windows, opening one connects to that host and offers the
            // user's credentials, so only local paths are read.
            case "file" when source.IsFile && string.IsNullOrEmpty(source.Host) && !source.IsUnc && File.Exists(source.LocalPath):
                await using (var file = File.OpenRead(source.LocalPath))
                {
                    return (await ReadLimitedAsync(file, cancellationToken).ConfigureAwait(false), source);
                }
            default:
                return (null, source);
        }
    }

    private static async Task<(Stream? Data, Uri Final)> FetchHttpAsync(Uri source, Func<Uri, bool> allowed, CancellationToken cancellationToken)
    {
        var address = source;
        for (var redirects = 0; ; redirects++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, address);
            // NOTE: headers first, so the body is read through ReadLimitedAsync rather than buffered whole.
            using var response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            if (IsRedirect(response) && response.Headers.Location is { } location)
            {
                var next = location.IsAbsoluteUri ? location : new Uri(address, location);
                if (redirects >= MaxRedirects || !next.IsAbsoluteUri || next.Scheme is not ("http" or "https")
                    || (address.Scheme == "https" && next.Scheme == "http") || !allowed(next))
                {
                    return (null, next);
                }
                address = next;
                continue;
            }
            if (!response.IsSuccessStatusCode || response.Content.Headers.ContentLength > MaxBytes)
            {
                return (null, address);
            }
            await using var body = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            return (await ReadLimitedAsync(body, cancellationToken).ConfigureAwait(false), address);
        }
    }

    private static bool IsRedirect(HttpResponseMessage response) => (int)response.StatusCode is 301 or 302 or 303 or 307 or 308;

    /// <summary>
    /// Copies at most <see cref="MaxBytes"/> from <paramref name="stream"/>; returns <see langword="null"/> when it holds
    /// more, so an endless or huge response does not fill the memory.
    /// </summary>
    public static async Task<MemoryStream?> ReadLimitedAsync(Stream stream, CancellationToken cancellationToken)
    {
        var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken).ConfigureAwait(false)) > 0)
        {
            if (buffer.Length + read > MaxBytes)
            {
                return null;
            }
            await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
        }
        buffer.Position = 0;
        return buffer;
    }
}

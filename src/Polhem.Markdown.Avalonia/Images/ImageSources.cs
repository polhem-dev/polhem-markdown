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

    /// <summary>The most redirects followed for one image.</summary>
    private const int MaxRedirects = 10;

    /// <summary>How long one image may take, its redirects included, before it is given up.</summary>
    private static readonly TimeSpan s_deadline = TimeSpan.FromSeconds(20);

    // NOTE: redirects are followed here rather than by the handler, so each address is checked before it is requested.
    // HttpClientHandler keeps the platform's own handler on iOS and Android, with its proxy and certificate settings.
    // In a browser, which cannot hand a redirect back, the browser follows it; the Avalonia viewer does not target one.
    private static readonly HttpClient s_http = new(new HttpClientHandler { AllowAutoRedirect = OperatingSystem.IsBrowser() })
    {
        Timeout = Timeout.InfiniteTimeSpan,
    };

    /// <summary>The client the loader uses, which tests replace to answer without a network.</summary>
    internal static HttpClient Http { get; set; } = s_http;

    /// <summary>
    /// The image's bytes and the address they finally came from, after any redirect, which decides whether an SVG among
    /// them is trusted. A redirect is followed only to an address <paramref name="allowed"/> accepts, and not from
    /// <c>https</c> to <c>http</c>; otherwise there are no bytes. A redirect those allow is then put to
    /// <paramref name="consent"/>, when there is one; when it refuses, there are no bytes and <c>HeldBack</c> is set,
    /// so the image can be asked for again once the host consents.
    /// </summary>
    public static async Task<(Stream? Data, Uri Final, bool HeldBack)> FetchAsync(
        Uri source, Func<Uri, bool> allowed, Func<Uri, Task<bool>>? consent, CancellationToken cancellationToken)
    {
        switch (source.Scheme)
        {
            case "http" or "https":
                return await FetchHttpAsync(source, allowed, consent, cancellationToken).ConfigureAwait(false);
            // NOTE: a file URI with a host is a network share. On Windows, opening one connects to that host and offers the
            // user's credentials, so only local paths are read.
            case "file" when source.IsFile && string.IsNullOrEmpty(source.Host) && !source.IsUnc && File.Exists(source.LocalPath):
                await using (var file = File.OpenRead(source.LocalPath))
                {
                    return (await ReadLimitedAsync(file, cancellationToken).ConfigureAwait(false), source, false);
                }
            default:
                return (null, source, false);
        }
    }

    private static async Task<(Stream? Data, Uri Final, bool HeldBack)> FetchHttpAsync(
        Uri source, Func<Uri, bool> allowed, Func<Uri, Task<bool>>? consent, CancellationToken cancellationToken)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(s_deadline);
        try
        {
            return await FollowAsync(source, allowed, consent, deadline.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // The image took longer than the deadline, as an HttpClient timeout would end it.
            throw new TaskCanceledException($"The image did not load within {s_deadline.TotalSeconds} seconds.");
        }
    }

    private static async Task<(Stream? Data, Uri Final, bool HeldBack)> FollowAsync(
        Uri source, Func<Uri, bool> allowed, Func<Uri, Task<bool>>? consent, CancellationToken cancellationToken)
    {
        var address = source;
        for (var redirects = 0; redirects <= MaxRedirects; redirects++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, address);
            // NOTE: headers first, so the body is read through ReadLimitedAsync rather than buffered whole.
            using var response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            if (IsRedirect(response) && response.Headers.Location is { } location)
            {
                var next = location.IsAbsoluteUri ? location : new Uri(address, location);
                if (redirects == MaxRedirects || !CanFollow(address, next, allowed))
                {
                    return (null, next, false);
                }
                if (consent is not null && !await consent(next).ConfigureAwait(false))
                {
                    return (null, next, true);
                }
                address = next;
                continue;
            }
            if (!response.IsSuccessStatusCode || response.Content.Headers.ContentLength > MaxBytes)
            {
                return (null, address, false);
            }
            await using var body = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            return (await ReadLimitedAsync(body, cancellationToken).ConfigureAwait(false), address, false);
        }
        return (null, address, false);
    }

    /// <summary>
    /// Whether a redirect from <paramref name="address"/> to <paramref name="next"/> may be followed: to <c>http</c> or
    /// <c>https</c>, not from <c>https</c> to <c>http</c>, and to an address <paramref name="allowed"/> accepts.
    /// </summary>
    private static bool CanFollow(Uri address, Uri next, Func<Uri, bool> allowed) =>
        next.IsAbsoluteUri && next.Scheme is "http" or "https"
        && !(address.Scheme == "https" && next.Scheme == "http") && allowed(next);

    private static bool IsRedirect(HttpResponseMessage response) => (int)response.StatusCode is 300 or 301 or 302 or 303 or 307 or 308;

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

using Avalonia.Threading;
using Polhem.Markdown.Avalonia.Images;
using Polhem.Markdown.Model;

namespace Polhem.Markdown.Avalonia;

public partial class MarkdownViewer
{
    /// <summary>The most bytes the decoded images of one viewer may take; images beyond it show their alternative text.</summary>
    internal const long ImageBudgetBytes = 256L * 1024 * 1024;

    /// <summary>How many images one viewer loads and decodes at the same time.</summary>
    internal const int MaxConcurrentImageLoads = 4;

    private readonly Dictionary<Uri, Task<LoadedImage?>> _images = [];

    private readonly ImageBudget _imageBudget = new(ImageBudgetBytes);
    private readonly SemaphoreSlim _imageSlots = new(MaxConcurrentImageLoads);

    private Func<Uri, CancellationToken, Task<Stream?>>? _imageLoader;

    /// <summary>
    /// Gets or sets what loads an image: it returns the image's bytes, or <see langword="null"/> when the image cannot be
    /// had. <see langword="null"/> uses the viewer's own loader, which fetches <c>http</c> and <c>https</c> images and
    /// reads <c>file</c> ones.
    /// </summary>
    /// <remarks>
    /// Set it to add authentication, caching or a proxy. It is called only for sources whose scheme is in
    /// <see cref="MarkdownOptions.AllowedImageSchemes"/>, whose host <see cref="MarkdownOptions.AllowedImageHosts"/>
    /// allows, and that <see cref="ImageRequestFilter"/> does not hold back. It answers for any redirect it follows: with a host list, turn off automatic redirects and check each
    /// target, or the list does not hold past the first request. It runs on a background thread, once per source while
    /// the viewer remembers it; an image larger than 10 MB, one that cannot be decoded, and one past the viewer's budget for decoded
    /// images show their alternative text. An SVG image is drawn only from a host in <see cref="TrustedSvgHosts"/>, and
    /// without fetching anything it refers to.
    /// </remarks>
    public Func<Uri, CancellationToken, Task<Stream?>>? ImageLoader
    {
        get => _imageLoader;
        set
        {
            _imageLoader = value;
            foreach (var loading in _images.Values)
            {
                ReleaseWhenLoaded(loading);
            }
            _images.Clear();
            _heldBack.Clear();
            Update(fullRebuild: true);
        }
    }

    /// <summary>
    /// Gets the hosts whose <c>https</c> SVG images the viewer draws, compared without regard to case. The default is a
    /// few badge services, such as <c>img.shields.io</c>, <c>badgen.net</c>, <c>codecov.io</c> and <c>sonarcloud.io</c>; GitHub's workflow
    /// badges are drawn too.
    /// </summary>
    /// <remarks>
    /// An SVG from any other host shows its alternative text. Drawing an SVG means running a complex parser on what the
    /// server sends, and a small hostile file can exhaust the processor and memory, which no SVG renderer for .NET
    /// bounds. The default hosts generate their badges themselves and serve nothing a user uploaded. Add a host only when
    /// it serves no file a user can upload (a code host's raw files, a build's artifacts) and its SVG is trusted as much
    /// as code. With the viewer's own loader, the address an image finally came from, after any redirect, must be
    /// trusted too. A change applies to images loaded afterwards.
    /// </remarks>
    public ISet<string> TrustedSvgHosts { get; } = new HashSet<string>(SvgTrust.DefaultHosts, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Whether the viewer's own loader may request an address, such as the target of a redirect: its scheme and its host
    /// are allowed by <see cref="Options"/>, as they are now. The sets are copied, as the loader runs on another thread.
    /// </summary>
    internal Func<Uri, bool> ImageAddressPolicy()
    {
        var options = Options ?? new MarkdownOptions();
        var schemes = new HashSet<string>(options.AllowedImageSchemes, StringComparer.OrdinalIgnoreCase);
        var hosts = new ImageHosts(options.AllowedImageHosts);
        return uri => schemes.Contains(uri.Scheme) && hosts.Allows(uri);
    }

    /// <summary>The bytes the decoded images take now, for tests.</summary>
    internal long ImageBytesInUse => _imageBudget.Used;

    /// <summary>
    /// The image at <paramref name="source"/>, loaded once and remembered while the text shows it, so a reply that is
    /// still arriving does not fetch its images again on every change.
    /// </summary>
    internal Task<LoadedImage?> LoadImage(Uri source)
    {
        if (_images.TryGetValue(source, out var loading))
        {
            return loading;
        }
        if (ImageRequestFilter is { } filter && !filter(source))
        {
            return HoldBack(source);
        }
        var loader = _imageLoader;
        var allowed = ImageAddressPolicy();
        var consent = ImageRequestConsent();
        Task<LoadedImage?>? self = null;
        var trustedHosts = new HashSet<string>(TrustedSvgHosts, StringComparer.OrdinalIgnoreCase);
        loading = Task.Run(async () =>
        {
            // NOTE: loads wait for one another past a few at a time, so a reply with many image addresses costs no more
            // memory and processor time at once than a few images do.
            await _imageSlots.WaitAsync().ConfigureAwait(false);
            try
            {
                // NOTE: an SVG is drawn only when trusted (ADR-001). With the viewer's own loader the address it finally
                // came from counts too, so a trusted host cannot redirect to an untrusted one; a host's loader answers for
                // where it fetches.
                Stream? stream;
                var trusted = SvgTrust.IsTrusted(source, trustedHosts);
                if (loader is null)
                {
                    var (data, final, heldBack) = await ImageSources.FetchAsync(source, allowed, consent, CancellationToken.None).ConfigureAwait(false);
                    if (heldBack)
                    {
                        // NOTE: posted, so it runs after `self` is assigned below, which happens on the UI thread.
                        Dispatcher.UIThread.Post(() => HeldBackOnRedirect(source, final, self!));
                    }
                    stream = data;
                    trusted = trusted && SvgTrust.IsTrusted(final, trustedHosts);
                }
                else
                {
                    stream = await loader(source, CancellationToken.None).ConfigureAwait(false);
                }
                await using var owned = stream;
                if (stream is null)
                {
                    return null;
                }
                using var bytes = await ImageSources.ReadLimitedAsync(stream, CancellationToken.None).ConfigureAwait(false);
                return bytes is null ? null : ImageDecoder.Decode(bytes, _imageBudget, svgTrusted: trusted);
            }
            finally
            {
                _imageSlots.Release();
            }
        });
        self = loading;
        _images[source] = loading;
        return loading;
    }

    /// <summary>
    /// Forgets the images the text no longer shows, so the cache, and the budget it holds, follow the text: a reply that
    /// grows keeps its images, and a new text starts from an empty budget.
    /// </summary>
    private void ForgetImagesNotIn(DocumentNode document)
    {
        if (_images.Count == 0 && _imageReloads.Count == 0)
        {
            return;
        }
        var shown = document.Blocks.SelectMany(NodeTree.SelfAndDescendants).OfType<ImageNode>().Select(image => image.SourceFor(IsDarkTheme)).ToHashSet();
        foreach (var source in _images.Keys.Where(source => !shown.Contains(source)).ToList())
        {
            ReleaseWhenLoaded(_images[source]);
            _images.Remove(source);
        }
        _heldBack.RemoveAll(source => !shown.Contains(source));
        foreach (var source in _imageReloads.Keys.Where(source => !shown.Contains(source)).ToList())
        {
            _imageReloads.Remove(source);
        }
    }

    /// <summary>Gives a forgotten image's bytes back to the budget, now or when its load ends.</summary>
    private void ReleaseWhenLoaded(Task<LoadedImage?> loading)
    {
        if (loading.IsCompleted)
        {
            if (loading.IsCompletedSuccessfully && loading.Result is { } loaded)
            {
                _imageBudget.Release(loaded.Bytes);
            }
            return;
        }
        _ = loading.ContinueWith(
            finished => ReleaseWhenLoaded(finished),
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }
}

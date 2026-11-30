using Avalonia.Threading;
using Polhem.Markdown.Avalonia.Images;

namespace Polhem.Markdown.Avalonia;

public partial class MarkdownViewer
{
    /// <summary>The sources held back for the current text, in the order they were held back.</summary>
    private readonly List<Uri> _heldBack = [];

    /// <summary>
    /// How many times each source was loaded again by <see cref="ReloadHeldBackImages"/>, which is part of the key of
    /// a block that shows it, so only those blocks are built again.
    /// </summary>
    private readonly Dictionary<Uri, int> _imageReloads = [];

    /// <summary>
    /// Gets or sets what decides, for each image source, whether the viewer requests it now. <see langword="false"/>
    /// holds the image back: it shows its alternative text, and its source is listed in <see cref="HeldBackImages"/>.
    /// <see langword="null"/>, the default, requests every image the options allow.
    /// </summary>
    /// <remarks>
    /// <para>
    /// It is called on the UI thread, for each source whose scheme is in
    /// <see cref="MarkdownOptions.AllowedImageSchemes"/> and whose host <see cref="MarkdownOptions.AllowedImageHosts"/>
    /// allows, before <see cref="ImageLoader"/> or the viewer's own loader is asked for it. With the viewer's own
    /// loader it is also called for each redirect target that the options allow, before that target is requested;
    /// refusing one holds back the image the text names. A host's <see cref="ImageLoader"/> answers for its own
    /// redirects. The viewer's own loader keeps checking every redirect against the options and draws an SVG only from
    /// a trusted final address, as without a filter.
    /// </para>
    /// <para>
    /// IMPORTANT: set it before <see cref="Markdown"/>. A change applies to the images requested afterwards and to the
    /// redirects met afterwards; an image already requested is not stopped. To load the images held back once the user
    /// agrees, change what the filter answers and call <see cref="ReloadHeldBackImages"/>.
    /// </para>
    /// <para>
    /// <see cref="HeldBackImages"/> lists the sources the text names. When a redirect target is refused, the filter is
    /// the only place that sees that target, so a host that wants to name the sites it refused records them there.
    /// Saving an image asks the filter again, and saves nothing when it refuses.
    /// </para>
    /// </remarks>
    /// <example>
    /// <code language="csharp">
    /// var allowAll = false;
    /// viewer.ImageRequestFilter = source => allowAll || source.Host == documentAddress.Host;
    /// viewer.HeldBackImagesChanged += (_, _) => bar.IsVisible = viewer.HeldBackImages.Count > 0;
    /// // When the user presses Load:
    /// allowAll = true;
    /// viewer.ReloadHeldBackImages();
    /// </code>
    /// </example>
    public Func<Uri, bool>? ImageRequestFilter { get; set; }

    /// <summary>
    /// Gets the sources of the images the current text shows that <see cref="ImageRequestFilter"/> held back, in the
    /// order they were held back, each once. It is a new list whenever it changes, and empty when none is held back.
    /// </summary>
    public IReadOnlyList<Uri> HeldBackImages { get; private set; } = [];

    /// <summary>
    /// Occurs on the UI thread when <see cref="HeldBackImages"/> changes: an image is held back, or one held back is
    /// loaded again or no longer in the text.
    /// </summary>
    /// <remarks>
    /// An image is held back when the text is shown or changed, or later, when the viewer's own loader meets a redirect
    /// the filter refuses.
    /// </remarks>
    public event EventHandler? HeldBackImagesChanged;

    /// <summary>
    /// Asks again for the images held back, with <see cref="ImageRequestFilter"/> as it is now. The images already shown
    /// are kept and not fetched again; only the blocks with an image held back are built again.
    /// </summary>
    public void ReloadHeldBackImages()
    {
        if (_heldBack.Count == 0)
        {
            return;
        }
        foreach (var source in _heldBack)
        {
            // NOTE: a held-back image never loaded, so it holds none of the budget for decoded images.
            _images.Remove(source);
            _imageReloads[source] = _imageReloads.GetValueOrDefault(source) + 1;
        }
        _heldBack.Clear();
        Update(fullRebuild: false);
    }

    /// <summary>The part of a block key that names an image source, which changes when the image is loaded again.</summary>
    private string ImageKey(Uri source) =>
        _imageReloads.TryGetValue(source, out var reloads) ? source.AbsoluteUri + "\u0001" + reloads : source.AbsoluteUri;

    /// <summary>
    /// What the viewer's own loader asks before it follows a redirect: the filter as it is when the redirect is met, not
    /// when the load started, called on the UI thread. Without a filter then, the redirect is followed.
    /// </summary>
    internal Func<Uri, Task<bool>> ImageRequestConsent() =>
        target => Dispatcher.UIThread.InvokeAsync(() => ImageRequestFilter?.Invoke(target) ?? true).GetTask();

    /// <summary>Holds back the image at <paramref name="source"/>, which shows its alternative text until it is loaded again.</summary>
    private Task<LoadedImage?> HoldBack(Uri source)
    {
        var held = Task.FromResult<LoadedImage?>(null);
        _images[source] = held;
        _heldBack.Add(source);
        return held;
    }

    /// <summary>
    /// Holds back an image whose redirect to <paramref name="target"/> the filter refused, if the viewer still shows that
    /// load of it, and reports it. When the filter allows the target by now, as when the user agreed while this was
    /// queued, the image is loaded again instead, so it is not left held back after every image was allowed.
    /// </summary>
    private void HeldBackOnRedirect(Uri source, Uri target, Task<LoadedImage?> loading)
    {
        if (!_images.TryGetValue(source, out var current) || current != loading || _heldBack.Contains(source))
        {
            return;
        }
        _heldBack.Add(source);
        if (ImageRequestFilter?.Invoke(target) ?? true)
        {
            ReloadHeldBackImages();
            return;
        }
        PublishHeldBackImages();
    }

    /// <summary>Reports a change in the images held back, once the text has been built.</summary>
    private void PublishHeldBackImages()
    {
        if (HeldBackImages.SequenceEqual(_heldBack))
        {
            return;
        }
        HeldBackImages = [.. _heldBack];
        HeldBackImagesChanged?.Invoke(this, EventArgs.Empty);
    }
}

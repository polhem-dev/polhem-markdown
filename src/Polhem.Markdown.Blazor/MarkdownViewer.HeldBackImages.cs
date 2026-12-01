using Microsoft.AspNetCore.Components;
using Polhem.Markdown.Model;

namespace Polhem.Markdown.Blazor;

// Images a host holds back until the user agrees, as mail clients do (polhem-dev/polhem-markdown#170), as the Avalonia
// viewer lets it. The browser requests every image on the page, so the viewer decides before it writes one: an image held
// back is written as its alternative text, with no element that would request it.
public partial class MarkdownViewer
{
    /// <summary>What the filter answered for each source, asked once while the viewer shows it.</summary>
    private readonly Dictionary<Uri, bool> _imageRequests = [];

    /// <summary>How many times each source was loaded again, which is part of the key of a block that shows it.</summary>
    private readonly Dictionary<Uri, int> _imageReloads = [];

    private HashSet<Uri> _heldBack = [];
    private bool _heldBackChanged;

    /// <summary>
    /// Gets or sets what decides, for each image source, whether the viewer lets the browser request it now.
    /// <see langword="false"/> holds the image back: it shows its alternative text, and its source is listed in
    /// <see cref="HeldBackImages"/>. <see langword="null"/>, the default, lets every image the options allow load.
    /// </summary>
    /// <remarks>
    /// <para>
    /// It is called for each source whose scheme is in <see cref="MarkdownOptions.AllowedImageSchemes"/> and whose host
    /// <see cref="MarkdownOptions.AllowedImageHosts"/> allows, including the sources an image has for a dark or a light
    /// theme; an image any of whose sources is refused is held back whole. The answer for a source is kept while the
    /// viewer shows it, so a filter that answers differently later changes nothing until
    /// <see cref="ReloadHeldBackImagesAsync"/>. Set it before <see cref="Markdown"/>, or with it.
    /// </para>
    /// <para>
    /// The browser follows an image's redirects to any address, so the filter sees only the address the text names. The
    /// Avalonia viewer's own loader asks it about each redirect as well.
    /// </para>
    /// </remarks>
    /// <example>
    /// <code language="razor">
    /// &lt;MarkdownViewer @ref="viewer" Markdown="@text" ImageRequestFilter="Allow"
    ///                 OnHeldBackImagesChanged="sources => held = sources.Count" /&gt;
    ///
    /// @code {
    ///     private bool allowAll;
    ///     private bool Allow(Uri source) => allowAll || source.Host == documentAddress.Host;
    ///     // When the user presses Load:
    ///     private Task Load() { allowAll = true; return viewer.ReloadHeldBackImagesAsync(); }
    /// }
    /// </code>
    /// </example>
    [Parameter]
    public Func<Uri, bool>? ImageRequestFilter { get; set; }

    /// <summary>
    /// Gets or sets what happens when <see cref="HeldBackImages"/> changes: an image is held back, or one held back is
    /// loaded again or no longer in the text. It receives the new list.
    /// </summary>
    [Parameter]
    public EventCallback<IReadOnlyList<Uri>> OnHeldBackImagesChanged { get; set; }

    /// <summary>
    /// Gets the sources of the images the current text shows that <see cref="ImageRequestFilter"/> held back, in the
    /// order of the text, each once. It is a new list whenever it changes, and empty when none is held back.
    /// </summary>
    public IReadOnlyList<Uri> HeldBackImages { get; private set; } = [];

    /// <summary>
    /// Asks again for the images held back, with <see cref="ImageRequestFilter"/> as it is now. The images already shown
    /// stay and are not requested again; only the blocks with an image held back render again.
    /// </summary>
    /// <returns>A task that completes when the viewer has rendered and told the host of the change.</returns>
    public async Task ReloadHeldBackImagesAsync()
    {
        if (_heldBack.Count == 0)
        {
            return;
        }
        foreach (var source in _heldBack)
        {
            _imageRequests.Remove(source);
            _imageReloads[source] = _imageReloads.GetValueOrDefault(source) + 1;
        }
        DecideImages();
        _blockKeys = BlockKeys(TextToParse, _document);
        await InvokeAsync(StateHasChanged);
        await ReportHeldBackImagesAsync();
    }

    /// <summary>Whether <paramref name="image"/> is held back, and is to be written as its alternative text.</summary>
    internal bool IsHeldBack(ImageNode image) =>
        _heldBack.Count > 0 && Sources(image).Any(_heldBack.Contains);

    /// <summary>The part of a block's key that names an image source, which changes when the image is loaded again.</summary>
    private string ImageKey(Uri? source) =>
        source is not null && _imageReloads.TryGetValue(source, out var reloads)
            ? source.AbsoluteUri + "\u0001" + reloads
            : source?.AbsoluteUri ?? "";

    /// <summary>
    /// Asks the filter about the sources of the text it has not answered for, and works out which are held back. Called
    /// on the renderer's thread whenever the text changes.
    /// </summary>
    private void DecideImages()
    {
        var held = new List<Uri>();
        var shown = new HashSet<Uri>();
        foreach (var image in _document.Blocks.SelectMany(NodeTree.SelfAndDescendants).OfType<ImageNode>())
        {
            foreach (var source in Sources(image))
            {
                shown.Add(source);
                if (!_imageRequests.TryGetValue(source, out var allowed))
                {
                    allowed = ImageRequestFilter?.Invoke(source) ?? true;
                    _imageRequests[source] = allowed;
                }
                if (!allowed && !held.Contains(source))
                {
                    held.Add(source);
                }
            }
        }

        // NOTE: the answers for sources the text no longer shows go, so a text that streams in does not keep every one.
        foreach (var source in _imageRequests.Keys.Where(source => !shown.Contains(source)).ToList())
        {
            _imageRequests.Remove(source);
        }
        if (!held.SequenceEqual(HeldBackImages))
        {
            HeldBackImages = held;
            _heldBackChanged = true;
        }
        _heldBack = [.. held];
    }

    private async Task ReportHeldBackImagesAsync()
    {
        if (_heldBackChanged)
        {
            _heldBackChanged = false;
            await OnHeldBackImagesChanged.InvokeAsync(HeldBackImages);
        }
    }

    private static IEnumerable<Uri> Sources(ImageNode image)
    {
        yield return image.Source;
        if (image.DarkSource is { } dark)
        {
            yield return dark;
        }
        if (image.LightSource is { } light)
        {
            yield return light;
        }
    }
}

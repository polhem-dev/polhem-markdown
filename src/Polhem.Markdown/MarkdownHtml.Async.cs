using System.Text;
using Polhem.Markdown.Model;
using Polhem.Markdown.Output;

namespace Polhem.Markdown;

/// <summary>Writing HTML with images read asynchronously, such as from files or the web.</summary>
public static partial class MarkdownHtml
{
    /// <summary>How many images are read at a time.</summary>
    private const int ParallelImageReads = 4;

    /// <summary>
    /// Writes <paramref name="markdown"/> as an HTML fragment, as <see cref="ToFragment"/> does, with each image that
    /// <paramref name="readImage"/> returns the bytes of written as a <c>data:</c> URI.
    /// </summary>
    /// <param name="markdown">The Markdown text.</param>
    /// <param name="readImage">
    /// Returns the bytes of an image, or <see langword="null"/> to keep it as a link. It is called once for each source
    /// that passed the safety policy, a few at a time, before the HTML is written.
    /// </param>
    /// <param name="options">
    /// The settings the viewers use, such as the allowed schemes; <see langword="null"/> for the defaults.
    /// </param>
    /// <param name="htmlOptions">The settings of the HTML; <see langword="null"/> for the defaults.</param>
    /// <param name="cancellationToken">Ends the reads.</param>
    /// <returns>The HTML.</returns>
    /// <remarks>
    /// <paramref name="readImage"/> takes the place of <see cref="MarkdownHtmlOptions.ImageContent"/>, so that one must
    /// be <see langword="null"/>. An exception <paramref name="readImage"/> throws ends the call. The package never reads a
    /// file or the network itself.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="markdown"/> or <paramref name="readImage"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><see cref="MarkdownHtmlOptions.ImageContent"/> is set.</exception>
    public static async Task<string> ToFragmentAsync(
        string markdown,
        Func<Uri, CancellationToken, ValueTask<MarkdownImageContent?>> readImage,
        MarkdownOptions? options = null,
        MarkdownHtmlOptions? htmlOptions = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(markdown);
        ArgumentNullException.ThrowIfNull(readImage);
        htmlOptions ??= new MarkdownHtmlOptions();
        CheckNoImageContent(htmlOptions);
        var document = MarkdownModelBuilder.Build(markdown, options ?? new MarkdownOptions());
        return Fragment(document, await WithImagesAsync(document, htmlOptions, readImage, cancellationToken).ConfigureAwait(false));
    }

    /// <summary>
    /// Writes <paramref name="markdown"/> as a standalone HTML page, as <see cref="ToPage"/> does, with each image that
    /// <paramref name="readImage"/> returns the bytes of written into the page as a <c>data:</c> URI.
    /// </summary>
    /// <param name="markdown">The Markdown text.</param>
    /// <param name="readImage">
    /// Returns the bytes of an image, or <see langword="null"/> to keep it as a link. It is called once for each source
    /// that passed the safety policy, a few at a time, before the HTML is written.
    /// </param>
    /// <param name="options">
    /// The settings the viewers use, such as the allowed schemes; <see langword="null"/> for the defaults.
    /// </param>
    /// <param name="htmlOptions">
    /// The settings of the HTML, such as the page's title; <see langword="null"/> for the defaults.
    /// </param>
    /// <param name="cancellationToken">Ends the reads.</param>
    /// <returns>The HTML of the page.</returns>
    /// <remarks>
    /// <paramref name="readImage"/> takes the place of <see cref="MarkdownHtmlOptions.ImageContent"/>, so that one must
    /// be <see langword="null"/>. An exception <paramref name="readImage"/> throws ends the call. The package never reads a
    /// file or the network itself.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="markdown"/> or <paramref name="readImage"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">
    /// <see cref="MarkdownHtmlOptions.ImageContent"/> is set, or <see cref="MarkdownHtmlOptions.StyleSheet"/> contains
    /// <c>&lt;/style</c>.
    /// </exception>
    public static async Task<string> ToPageAsync(
        string markdown,
        Func<Uri, CancellationToken, ValueTask<MarkdownImageContent?>> readImage,
        MarkdownOptions? options = null,
        MarkdownHtmlOptions? htmlOptions = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(markdown);
        ArgumentNullException.ThrowIfNull(readImage);
        htmlOptions ??= new MarkdownHtmlOptions();
        CheckNoImageContent(htmlOptions);
        CheckStyleSheet(htmlOptions);
        var document = MarkdownModelBuilder.Build(markdown, options ?? new MarkdownOptions());
        return Page(document, await WithImagesAsync(document, htmlOptions, readImage, cancellationToken).ConfigureAwait(false));
    }

    private static void CheckNoImageContent(MarkdownHtmlOptions htmlOptions)
    {
        if (htmlOptions.ImageContent is not null)
        {
            throw new ArgumentException("Set ImageContent or pass readImage, not both.", nameof(htmlOptions));
        }
    }

    /// <summary>
    /// Reads the images <paramref name="document"/> would be written with, and returns a copy of
    /// <paramref name="htmlOptions"/> whose <see cref="MarkdownHtmlOptions.ImageContent"/> gives what was read.
    /// </summary>
    private static async Task<MarkdownHtmlOptions> WithImagesAsync(
        DocumentNode document,
        MarkdownHtmlOptions htmlOptions,
        Func<Uri, CancellationToken, ValueTask<MarkdownImageContent?>> readImage,
        CancellationToken cancellationToken)
    {
        // The writer asks for every source the policy lets through, the sources for a dark or a light theme included, so
        // a first pass that writes nothing collects exactly those.
        var sources = new HashSet<Uri>();
        new HtmlWriter(new StringBuilder(), new MarkdownHtmlOptions
        {
            ImageContent = source =>
            {
                sources.Add(source);
                return null;
            },
        }).Document(document);

        var contents = new Dictionary<Uri, MarkdownImageContent>();
        await Parallel.ForEachAsync(
            sources,
            new ParallelOptions { MaxDegreeOfParallelism = ParallelImageReads, CancellationToken = cancellationToken },
            async (source, token) =>
            {
                if (await readImage(source, token).ConfigureAwait(false) is { } content)
                {
                    lock (contents)
                    {
                        contents[source] = content;
                    }
                }
            }).ConfigureAwait(false);

        return htmlOptions.WithImageContent(source => contents.GetValueOrDefault(source));
    }
}

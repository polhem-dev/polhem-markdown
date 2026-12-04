namespace Polhem.Markdown;

/// <summary>
/// Settings shared by the Markdown viewers.
/// </summary>
public sealed class MarkdownOptions
{
    /// <summary>
    /// Gets the URI schemes a link may use, compared without regard to case. The default is <c>http</c>, <c>https</c>
    /// and <c>mailto</c>.
    /// </summary>
    /// <remarks>
    /// A link with any other scheme is shown as its text and cannot be clicked, and so is a relative link unless
    /// <see cref="BaseUri"/> is set, in which case the scheme of the resolved link is checked. Add a scheme of the host's
    /// own (for example one that opens a form) to make such links clickable; the viewer then reports them to the host,
    /// which decides what they do.
    /// </remarks>
    public ISet<string> AllowedLinkSchemes { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "http",
        "https",
        "mailto",
    };

    /// <summary>
    /// Gets the URI schemes an image may be loaded from, compared without regard to case. The default is <c>https</c>.
    /// </summary>
    /// <remarks>
    /// An image whose source, written or resolved against <see cref="BaseUri"/>, uses any other scheme shows its
    /// alternative text, as every image does when the set is empty. Loading an image tells its server that the text was
    /// viewed; clear the set to show no remote images at all, or add <c>file</c> for images next to a local document.
    /// </remarks>
    public ISet<string> AllowedImageSchemes { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "https",
    };

    /// <summary>
    /// Gets the hosts an image may be loaded from, after its scheme is allowed by <see cref="AllowedImageSchemes"/>. The
    /// default, an empty set, allows any host.
    /// </summary>
    /// <remarks>
    /// <para>
    /// With any entry, an image loads only when its host matches one, and every other image shows its alternative text, as
    /// one with a disallowed scheme does. The check applies to the source as written or resolved against
    /// <see cref="BaseUri"/>, to every source of an image, those for a dark or a light theme included, in both viewers and
    /// in <see cref="MarkdownHtml"/>. An image without a host, such as a <c>file</c> one, matches no entry.
    /// </para>
    /// <para>
    /// An entry is a host, not an address: <c>docs.example.com</c> matches that host only, not its subdomains;
    /// <c>*.cdn.example.com</c> matches the subdomains of <c>cdn.example.com</c>, not that host itself. Hosts are compared
    /// in their IDN form (<see cref="Uri.IdnHost"/>), without regard to case. An entry may name a port
    /// (<c>example.com:8443</c>); one without matches the scheme's default port only. An entry that names no host, such as
    /// <c>https://example.com</c>, matches nothing. The set is read when a text is built, and again when an image is loaded.
    /// </para>
    /// <para>
    /// The check is on the address an image is written with. What follows a redirect from an allowed host differs:
    /// the Avalonia viewer's own loader follows one only to an address the scheme and host sets allow; a host's own
    /// <c>ImageLoader</c> answers for its redirects; and the Blazor viewer's images, like the images of a page from
    /// <see cref="MarkdownHtml"/>, are loaded by the browser, which follows a redirect anywhere. So list only hosts the
    /// application controls, with no open redirect: a host where anyone can publish a file, or read the requests, gives no
    /// protection. The set decides where requests go, not what an image shows.
    /// </para>
    /// </remarks>
    public ISet<string> AllowedImageHosts { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Gets or sets whether <c>mermaid</c> code blocks are drawn as diagrams. The default is <see langword="true"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The diagrams are drawn by Mermaider (<see href="https://github.com/nullean/mermaider"/>), a .NET library that parses,
    /// lays out and draws the Mermaid diagram types without a browser; no script runs, and what it writes is checked
    /// against an allowlist of SVG elements and attributes. Both viewers show the same drawing, in the colors of the
    /// viewer's theme.
    /// </para>
    /// <para>
    /// A diagram Mermaider cannot draw shows as its code, as every block does when this is <see langword="false"/>: an
    /// unknown diagram type, a statement it does not support, a syntax error, or a source longer than 50,000 characters.
    /// </para>
    /// </remarks>
    public bool RenderMermaidDiagrams { get; set; } = true;

    /// <summary>
    /// Gets or sets whether front matter, the YAML (<c>---</c>) or TOML (<c>+++</c>) block at the top of a text, is shown.
    /// The default is <see langword="false"/>, which hides it, as tools that want only the prose expect.
    /// </summary>
    /// <remarks>
    /// <para>
    /// When shown, it is one block at the top, drawn alike by both viewers and by <see cref="MarkdownHtml"/>: the
    /// <c>title</c> field in the style of a level-one heading; <c>date</c>, <c>author</c> (or <c>authors</c>) and
    /// <c>tags</c> (or <c>categories</c>) in a line of small text under it, the tags as labels; and every other field in a
    /// list of keys and values, which the viewers show behind a toggle and <see cref="MarkdownHtml"/> shows open. A list is
    /// shown joined with commas, and a nested value as its source text.
    /// </para>
    /// <para>
    /// Values are text: Markdown in them is not rendered, and a value that is an address becomes a link only when its scheme
    /// is in <see cref="AllowedLinkSchemes"/>. The block is not a heading of the text: it is not in the headings the viewers
    /// list, and finding text passes over it. Front matter that cannot be read shows as a code block of its source. See
    /// <see cref="MarkdownFrontMatter"/> for what is read, and to read the fields without rendering.
    /// </para>
    /// </remarks>
    public bool ShowFrontMatter { get; set; }

    /// <summary>
    /// Gets or sets the absolute URI relative links resolve against, such as the address of the document being shown.
    /// The default is <see langword="null"/>, which leaves relative links as text.
    /// </summary>
    /// <remarks>
    /// A target such as <c>CHANGELOG.md</c>, <c>../README.md</c> or <c>/docs/setup.md</c> resolves by the standard URI
    /// rules, as in a browser, so a target starting with <c>/</c> resolves against the root of the base's host. The
    /// resolved link must still use a scheme in <see cref="AllowedLinkSchemes"/>: with a <c>file</c> base, add
    /// <c>file</c> to make the links clickable. A link to a heading of the same text (<c>#id</c>) is not affected.
    /// </remarks>
    /// <exception cref="ArgumentException">The value is not an absolute URI.</exception>
    public Uri? BaseUri
    {
        get => _baseUri;
        set
        {
            if (value is { IsAbsoluteUri: false })
            {
                throw new ArgumentException("The base URI must be absolute.", nameof(value));
            }
            _baseUri = value;
        }
    }

    private Uri? _baseUri;
}

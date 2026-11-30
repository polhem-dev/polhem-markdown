using System.Globalization;

namespace Polhem.Markdown;

/// <summary>
/// The hosts of <see cref="MarkdownOptions.AllowedImageHosts"/>, read once and kept in the form addresses are compared
/// in, for the model and for the Avalonia viewer's loader, which checks each redirect too.
/// </summary>
/// <remarks>
/// It copies the set when it is made, so a host that changes the options while a text is built, or an image is loaded,
/// does not change what that build or load checks, nor makes it fail.
/// </remarks>
internal sealed class ImageHosts
{
    private static readonly IdnMapping s_idn = new();

    private readonly List<Entry> _entries = [];

    /// <summary>Reads <paramref name="hosts"/>, skipping entries no address can match.</summary>
    public ImageHosts(IEnumerable<string> hosts)
    {
        foreach (var host in hosts.ToList())
        {
            IsEmpty = false;
            if (Parse(host) is { } entry)
            {
                _entries.Add(entry);
            }
        }
    }

    /// <summary>Whether no host was listed, which allows any host.</summary>
    public bool IsEmpty { get; } = true;

    /// <summary>
    /// Whether an image at <paramref name="uri"/> may load: any address when no host was listed, otherwise one whose host
    /// and port match an entry.
    /// </summary>
    public bool Allows(Uri uri)
    {
        if (IsEmpty)
        {
            return true;
        }
        if (!uri.IsAbsoluteUri)
        {
            return false;
        }
        var host = Normalize(uri.IdnHost);
        return host.Length > 0 && _entries.Exists(entry => entry.Matches(host, uri));
    }

    /// <summary>Whether a single <paramref name="entry"/> matches <paramref name="uri"/>, for the tests.</summary>
    internal static bool Matches(string entry, Uri uri) => new ImageHosts([entry]).Allows(uri);

    /// <summary>
    /// An entry: a host, or with a <c>*.</c> prefix the subdomains of one, in ASCII form, and its port if it names one.
    /// </summary>
    private readonly record struct Entry(string Host, bool Subdomains, int? Port)
    {
        public bool Matches(string host, Uri uri)
        {
            if (Port is { } port ? uri.Port != port : !uri.IsDefaultPort)
            {
                return false;
            }
            return Subdomains
                ? host.Length > Host.Length + 1 && host.EndsWith("." + Host, StringComparison.OrdinalIgnoreCase)
                : string.Equals(host, Host, StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>
    /// The entry an item of the set names, or <see langword="null"/> when it names none: an address with a scheme, such
    /// as <c>https://example.com</c>, is not a host.
    /// </summary>
    private static Entry? Parse(string? item)
    {
        if (item is null || !TrySplit(item.Trim(), out var pattern, out var port))
        {
            return null;
        }
        var subdomains = pattern.StartsWith("*.", StringComparison.Ordinal);
        var host = Ascii(subdomains ? pattern[2..] : pattern);
        return host.Length == 0 ? null : new Entry(host, subdomains, port);
    }

    /// <summary>Splits an entry into its host and its port, if it names one: <c>example.com:8443</c>, <c>[::1]:8443</c>.</summary>
    private static bool TrySplit(string entry, out string host, out int? port)
    {
        host = entry;
        port = null;
        var colon = entry.LastIndexOf(':');
        var bracket = entry.LastIndexOf(']');
        if (colon < 0 || colon < bracket || (bracket < 0 && entry.IndexOf(':') != colon))
        {
            // No port, or a bare IPv6 address, whose colons are not a port.
            return entry.Length > 0;
        }
        if (!int.TryParse(entry.AsSpan(colon + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            || number is < 1 or > 65535)
        {
            return false;
        }
        host = entry[..colon];
        port = number;
        return host.Length > 0;
    }

    /// <summary>The ASCII form of a host as an entry writes it, as <see cref="Uri.IdnHost"/> gives an address's.</summary>
    private static string Ascii(string host)
    {
        host = Normalize(host);
        if (host.Length == 0 || host.Contains(':', StringComparison.Ordinal))
        {
            // An IPv6 address, which has no IDN form.
            return host;
        }
        try
        {
            return s_idn.GetAscii(host);
        }
        catch (ArgumentException)
        {
            // Not a valid name, which no address's host equals.
            return "";
        }
    }

    /// <summary>A host without the brackets of an IPv6 address or a final dot, which name the same host.</summary>
    private static string Normalize(string host) => host.Trim('[', ']').TrimEnd('.');
}

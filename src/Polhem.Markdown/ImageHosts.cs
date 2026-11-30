using System.Globalization;

namespace Polhem.Markdown;

/// <summary>
/// Matches an image's address against <see cref="MarkdownOptions.AllowedImageHosts"/>, for the model and for the
/// Avalonia viewer's loader, which checks each redirect too.
/// </summary>
internal static class ImageHosts
{
    private static readonly IdnMapping s_idn = new();

    /// <summary>
    /// Whether an image at <paramref name="uri"/> may load under <paramref name="hosts"/>: any address when the set is
    /// empty, otherwise one whose host and port match an entry.
    /// </summary>
    public static bool Allows(IEnumerable<string> hosts, Uri uri)
    {
        var any = false;
        foreach (var entry in hosts)
        {
            any = true;
            if (Matches(entry, uri))
            {
                return true;
            }
        }
        return !any;
    }

    /// <summary>
    /// Whether <paramref name="entry"/> names <paramref name="uri"/>'s host: the same host, or with a <c>*.</c> prefix one
    /// of its subdomains, compared by their IDN form without regard to case; and, when the entry names a port, that port,
    /// otherwise the scheme's default one.
    /// </summary>
    internal static bool Matches(string entry, Uri uri)
    {
        if (!uri.IsAbsoluteUri || entry is null || !TrySplit(entry.Trim(), out var pattern, out var port))
        {
            return false;
        }
        var host = Normalize(uri.IdnHost);
        if (host.Length == 0 || (port is { } named ? uri.Port != named : !uri.IsDefaultPort))
        {
            return false;
        }
        if (pattern.StartsWith("*.", StringComparison.Ordinal))
        {
            var domain = Ascii(pattern[2..]);
            return domain.Length > 0 && host.Length > domain.Length + 1
                && host.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase);
        }
        return string.Equals(host, Ascii(pattern), StringComparison.OrdinalIgnoreCase);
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

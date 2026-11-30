namespace Polhem.Markdown.Avalonia.Images;

/// <summary>Tells a <c>file</c> address that names a file on this computer from one that names a share on another.</summary>
internal static class LocalFile
{
    /// <summary>
    /// The full path of a <c>file</c> address that names a file on this computer. Returns <see langword="false"/> for any
    /// other address, and for one that names a share on another computer in any spelling: with a host, as a UNC path, or
    /// with the path's leading slashes escaped as <c>%2F</c> or <c>%5C</c>.
    /// </summary>
    /// <remarks>
    /// WARNING: on Windows, looking at a file on another computer connects to it and hands it the user's credentials, so
    /// this check comes before any use of the path, even <see cref="File.Exists(string)"/>.
    /// NOTE: the check reads the path only, so a symbolic link on the way that points to a share is followed. Windows
    /// creates such links only for an administrator or in developer mode, and Git and zip archives do not by default.
    /// </remarks>
    public static bool TryGetPath(Uri address, out string path)
    {
        path = string.Empty;
        if (!address.IsAbsoluteUri || !address.IsFile || address.IsUnc || address.Host.Length > 0)
        {
            return false;
        }
        var local = address.LocalPath;
        // Two separators at the start name a share on Windows, whichever way the address spelled them.
        if (local.Length >= 2 && IsSeparator(local[0]) && IsSeparator(local[1]))
        {
            return false;
        }
        string full;
        try
        {
            full = Path.GetFullPath(local);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
        if (OperatingSystem.IsWindows() ? !IsDriveRoot(Path.GetPathRoot(full)) : !full.StartsWith('/'))
        {
            return false;
        }
        path = full;
        return true;
    }

    /// <summary>
    /// Whether <paramref name="root"/>, a Windows path's root, is a drive's own, such as <c>C:\</c>. A share
    /// (<c>\\host\share\</c>) and a device path (<c>\\?\</c> or <c>\\.\</c>) have longer roots.
    /// </summary>
    internal static bool IsDriveRoot(string? root) =>
        root is { Length: 3 } && char.IsAsciiLetter(root[0]) && root[1] == ':' && root[2] == '\\';

    private static bool IsSeparator(char c) => c is '/' or '\\';
}

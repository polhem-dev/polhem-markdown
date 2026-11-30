using Polhem.Markdown.Avalonia.Images;

namespace Polhem.Markdown.Avalonia.UnitTests;

public class LocalFileTests
{
    [Fact(DisplayName = "A file address on this computer gives its full path")]
    public void TryGetPath_Local_GivesFullPath()
    {
        var file = Path.Combine(Path.GetTempPath(), "notes", "a b.png");

        Assert.True(LocalFile.TryGetPath(new Uri(file), out var path));
        Assert.Equal(Path.GetFullPath(file), path);
    }

    [Theory(DisplayName = "A file address that names a share on another computer, in any spelling, is not a local file")]
    [InlineData("file://evil.example/share/x.png")]
    [InlineData("file:////evil.example/share/x.png")]
    [InlineData("file://///evil.example/share/x.png")]
    [InlineData("file:///%2Fevil.example/share/x.png")]
    [InlineData("file:///%5Cevil.example/share/x.png")]
    [InlineData("file:///%2F%2Fevil.example/share/x.png")]
    [InlineData("file:///%5C%5Cevil.example/share/x.png")]
    [InlineData(@"\\evil.example\share\x.png")]
    public void TryGetPath_Share_IsRefused(string address)
    {
        Assert.False(LocalFile.TryGetPath(new Uri(address), out var path));
        Assert.Empty(path);
    }

    [Theory(DisplayName = "A relative image that hides a share's slashes, resolved against a folder, is not a local file")]
    [InlineData("/%2Fevil.example/share/x.png")]
    [InlineData("/%5Cevil.example/share/x.png")]
    public void TryGetPath_EscapedSlashesAgainstFolder_IsRefused(string relative)
    {
        var folder = new Uri(Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar);

        Assert.False(LocalFile.TryGetPath(new Uri(folder, relative), out _));
    }

    [Fact(DisplayName = "A file address whose path the system cannot take is not a local file")]
    public void TryGetPath_InvalidPath_IsRefused() =>
        Assert.False(LocalFile.TryGetPath(new Uri("file:///tmp/a%00b.png"), out _));

    [Theory(DisplayName = "An address that is not a file is not a local file")]
    [InlineData("https://example.com/x.png")]
    [InlineData("http://example.com/x.png")]
    public void TryGetPath_NotFile_IsRefused(string address) =>
        Assert.False(LocalFile.TryGetPath(new Uri(address), out _));

    [Theory(DisplayName = "Only a drive's own root counts as local on Windows")]
    [InlineData(@"C:\", true)]
    [InlineData(@"z:\", true)]
    [InlineData(@"\\evil.example\share", false)]
    [InlineData(@"\\evil.example\share\", false)]
    [InlineData(@"\\?\C:\", false)]
    [InlineData(@"\\.\C:\", false)]
    [InlineData(@"\\?\UNC\evil.example\share\", false)]
    [InlineData(@"\", false)]
    [InlineData("C:", false)]
    [InlineData(null, false)]
    public void IsDriveRoot_OnlyDriveRoots(string? root, bool expected) =>
        Assert.Equal(expected, LocalFile.IsDriveRoot(root));

    [Theory(DisplayName = "The viewer does not open a link to a share on another computer itself")]
    [InlineData("file://evil.example/share/x.md", false)]
    [InlineData("file:///%5Cevil.example/share/x.md", false)]
    [InlineData("file:///%2Fevil.example/share/x.md", false)]
    [InlineData("https://example.com/x.md", true)]
    [InlineData("mailto:someone@example.com", true)]
    public void CanLaunch_RefusesShares(string address, bool expected) =>
        Assert.Equal(expected, MarkdownViewer.CanLaunch(new Uri(address)));

    [Fact(DisplayName = "The viewer opens a link to a file on this computer itself")]
    public void CanLaunch_LocalFile() =>
        Assert.True(MarkdownViewer.CanLaunch(new Uri(Path.Combine(Path.GetTempPath(), "x.md"))));
}

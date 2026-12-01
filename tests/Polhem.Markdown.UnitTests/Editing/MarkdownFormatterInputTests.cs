using System.Text.RegularExpressions;
using Polhem.Markdown.Editing;
using static Polhem.Markdown.UnitTests.Editing.MarkdownFormatterTests;

namespace Polhem.Markdown.UnitTests.Editing;

/// <summary>
/// The edits for what is typed over a selection. The texts mark the selection with <c>«»</c> and a caret with <c>‸</c>,
/// as in <see cref="MarkdownFormatterTests"/>.
/// </summary>
public partial class MarkdownFormatterInputTests
{
    private static string Wrap(string marked, string typed)
    {
        var (text, start, length) = Parse(marked);
        return Show(text, MarkdownFormatter.WrapSelection(text, start, length, typed));
    }

    [Theory(DisplayName = "A marker typed over the selection wraps it, and the text stays selected")]
    [InlineData("a «word» b", "*", "a *«word»* b")]
    [InlineData("a «word» b", "_", "a _«word»_ b")]
    [InlineData("a «word» b", "`", "a `«word»` b")]
    [InlineData("a «word» b", "~", "a ~«word»~ b")]
    [InlineData("a «word» b", "[", "a [«word»] b")]
    [InlineData("a «word» b", "(", "a («word») b")]
    [InlineData("«one\ntwo»", "*", "*«one\ntwo»*")]
    public void WrapSelection_WrapsAndKeepsSelection(string before, string typed, string after)
    {
        Assert.Equal(after, Wrap(before, typed));
    }

    [Fact(DisplayName = "A marker typed twice over the selection makes it bold")]
    public void WrapSelection_Twice_MakesBold()
    {
        var (text, start, length) = Parse("a «word» b");
        var first = MarkdownFormatter.WrapSelection(text, start, length, "*")!.Value;
        text = text[..first.Start] + first.Text + text[(first.Start + first.Length)..];

        Assert.Equal("a **«word»** b", Show(text, MarkdownFormatter.WrapSelection(text, first.SelectionStart, first.SelectionLength, "*")));
    }

    [Fact(DisplayName = "The markers go around the selected text, not the white space at its ends")]
    public void WrapSelection_LeavesWhiteSpaceOutside()
    {
        Assert.Equal("a *«word»* b", Wrap("a« word »b", "*"));
    }

    [Theory(DisplayName = "With nothing selected, a selection of white space, or another character, the text is typed as usual")]
    [InlineData("a ‸b", "*")]
    [InlineData("a«  »b", "*")]
    [InlineData("a «word» b", "x")]
    [InlineData("a «word» b", "]")]
    [InlineData("a «word» b", "**")]
    [InlineData("a «word» b", "＊")]
    [InlineData("a «word» b", "")]
    public void WrapSelection_Otherwise_IsNull(string before, string typed)
    {
        var (text, start, length) = Parse(before);

        Assert.Null(MarkdownFormatter.WrapSelection(text, start, length, typed));
    }

    [Fact(DisplayName = "The Blazor editor's script sends the same markers the formatter wraps with")]
    public void WrapMarkers_MatchTheEditorScript()
    {
        var script = File.ReadAllText(Path.Combine(RepositoryPaths.SourceDirectory(), "Polhem.Markdown.Blazor", "wwwroot", "polhem-markdown-editor.js"));

        var markers = WrapMarkersRegex().Match(script);

        Assert.True(markers.Success);
        Assert.Equal(MarkdownFormatter.WrapMarkers, markers.Groups["markers"].Value);
    }

    [GeneratedRegex("""const wrapMarkers = "(?<markers>[^"]*)";""")]
    private static partial Regex WrapMarkersRegex();

    private static string PasteLink(string marked, string pasted)
    {
        var (text, start, length) = Parse(marked);
        return Show(text, MarkdownFormatter.PasteLink(text, start, length, pasted));
    }

    [Theory(DisplayName = "An address pasted over the selection makes it a link, with the caret after the link")]
    [InlineData("see «docs» now", "https://example.com/a?b=1#c", "see [docs](https://example.com/a?b=1#c)‸ now")]
    [InlineData("see «docs» now", "  https://example.com\r\n", "see [docs](https://example.com)‸ now")]
    [InlineData("«Ann»", "mailto:ann@example.com", "[Ann](mailto:ann@example.com)‸")]
    [InlineData("«x»", "HTTP://EXAMPLE.COM", "[x](HTTP://EXAMPLE.COM)‸")]
    [InlineData("a« word »b", "https://example.com", "a [word](https://example.com)‸ b")]
    [InlineData("«中文»", "https://例子.example/路徑", "[中文](https://例子.example/路徑)‸")]
    public void PasteLink_MakesLink(string before, string pasted, string after)
    {
        Assert.Equal(after, PasteLink(before, pasted));
    }

    [Theory(DisplayName = "An address whose parentheses pair up is written as it is, and one whose do not goes between angle brackets")]
    [InlineData("https://en.wikipedia.org/wiki/Set_(mathematics)", "[x](https://en.wikipedia.org/wiki/Set_(mathematics))‸")]
    [InlineData("https://example.com/a)b", "[x](<https://example.com/a)b>)‸")]
    [InlineData("https://example.com/a(b", "[x](<https://example.com/a(b>)‸")]
    public void PasteLink_Parentheses(string pasted, string after)
    {
        Assert.Equal(after, PasteLink("«x»", pasted));
    }

    [Theory(DisplayName = "An address with a scheme the viewers refuse is pasted as usual")]
    [InlineData("javascript:alert(1)")]
    [InlineData("JavaScript:alert(1)")]
    [InlineData("file:///etc/passwd")]
    [InlineData("ftp://example.com/file")]
    [InlineData("data:text/html,hi")]
    [InlineData("polhem:form/order")]
    public void PasteLink_RefusedScheme_IsNull(string pasted)
    {
        var (text, start, length) = Parse("see «docs» now");

        Assert.Null(MarkdownFormatter.PasteLink(text, start, length, pasted));
    }

    [Theory(DisplayName = "Text that is more than an address, or not an absolute one, is pasted as usual")]
    [InlineData("see https://example.com")]
    [InlineData("https://a.example https://b.example")]
    [InlineData("https://example.com\nmore")]
    [InlineData("https://exa mple.com")]
    [InlineData("www.example.com")]
    [InlineData("/docs/a.md")]
    [InlineData("docs")]
    [InlineData("https://")]
    [InlineData("https://example.com/<b>")]
    [InlineData("https://example.com/a\\b")]
    [InlineData("")]
    [InlineData("   ")]
    public void PasteLink_NotAnAddress_IsNull(string pasted)
    {
        var (text, start, length) = Parse("see «docs» now");

        Assert.Null(MarkdownFormatter.PasteLink(text, start, length, pasted));
    }

    [Theory(DisplayName = "With nothing selected, a selection across lines, or one of white space alone, the address is pasted as usual")]
    [InlineData("see ‸docs")]
    [InlineData("«one\ntwo»")]
    [InlineData("«one\r\ntwo»")]
    [InlineData("a«  »b")]
    public void PasteLink_Selection_IsNull(string before)
    {
        var (text, start, length) = Parse(before);

        Assert.Null(MarkdownFormatter.PasteLink(text, start, length, "https://example.com"));
    }
}

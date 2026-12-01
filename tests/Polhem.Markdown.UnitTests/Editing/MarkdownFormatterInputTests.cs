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
}

using Polhem.Markdown.Editing;
using static Polhem.Markdown.UnitTests.Editing.MarkdownFormatterTests;

namespace Polhem.Markdown.UnitTests.Editing;

/// <summary>
/// Moving between the cells of a pipe table and aligning it. The texts mark the selection with <c>«»</c> and a caret with
/// <c>‸</c>, as in <see cref="MarkdownFormatterTests"/>.
/// </summary>
public class MarkdownFormatterTableTests
{
    private static string Tab(string marked, bool backward = false)
    {
        var (text, start, length) = Parse(marked);
        return Show(text, MarkdownFormatter.MoveTableCell(text, start, length, backward));
    }

    private static string Format(string marked)
    {
        var (text, start, length) = Parse(marked);
        return Show(text, MarkdownFormatter.FormatTable(text, start, length));
    }

    [Fact(DisplayName = "Tab aligns the table and selects the text of the next cell")]
    public void Tab_AlignsAndSelectsNextCell()
    {
        Assert.Equal(
            "| a   | «bb»  |\n| --- | --- |\n| ccc | d   |",
            Tab("|a‸|bb|\n|---|---|\n|ccc|d|"));
    }

    [Theory(DisplayName = "Tab goes on in reading order, past the delimiter row, and Shift+Tab goes back")]
    [InlineData("| a | b‸ |\n|---|---|\n| c | d |", false, "| a   | b   |\n| --- | --- |\n| «c»   | d   |")]
    [InlineData("| a | b |\n|---|---|\n| c | d‸ |\n| e | f |", false, "| a   | b   |\n| --- | --- |\n| c   | d   |\n| «e»   | f   |")]
    [InlineData("| a | b |\n|---|---|\n| c‸ | d |", true, "| a   | «b»   |\n| --- | --- |\n| c   | d   |")]
    [InlineData("| a | b |\n|---|---|\n| c | d |\n| e‸ | f |", true, "| a   | b   |\n| --- | --- |\n| c   | «d»   |\n| e   | f   |")]
    [InlineData("| a | b‸ |\n|---|---|", true, "| «a»   | b   |\n| --- | --- |")]
    [InlineData("| a‸ | b |\n|---|---|", true, "| «a»   | b   |\n| --- | --- |")]
    [InlineData("| a | b |\n|-‸--|---|\n| c | d |", false, "| a   | b   |\n| --- | --- |\n| «c»   | d   |")]
    [InlineData("| a | b |\n|-‸--|---|\n| c | d |", true, "| a   | «b»   |\n| --- | --- |\n| c   | d   |")]
    public void Tab_MovesInReadingOrder(string before, bool backward, string after)
    {
        Assert.Equal(after, Tab(before, backward));
    }

    [Theory(DisplayName = "Tab in the last cell adds a row and goes to its first cell")]
    [InlineData("| a | b |\n|---|---|\n| c | d‸ |", "| a   | b   |\n| --- | --- |\n| c   | d   |\n| ‸    |     |")]
    [InlineData("| a | b‸ |\n|---|---|", "| a   | b   |\n| --- | --- |\n| ‸    |     |")]
    [InlineData("| a | b |\n|---|---|\n| c | d‸ |\n\nafter", "| a   | b   |\n| --- | --- |\n| c   | d   |\n| ‸    |     |\n\nafter")]
    public void Tab_LastCell_AddsRow(string before, string after)
    {
        Assert.Equal(after, Tab(before));
    }

    [Fact(DisplayName = "A bar escaped with a backslash is part of its cell")]
    public void Tab_EscapedBar_StaysInCell()
    {
        Assert.Equal(
            "| a \\| b | «c»   |\n| ------ | --- |",
            Tab("| a \\| b‸ | c |\n|---|---|"));
    }

    [Fact(DisplayName = "A bar inside inline code is part of its cell")]
    public void Tab_BarInInlineCode_StaysInCell()
    {
        Assert.Equal(
            "| `x|y` | «z»   |\n| ----- | --- |",
            Tab("| `x|y`‸ | z |\n|---|---|"));
    }

    [Fact(DisplayName = "A backtick with no closing one is not code, so a bar after it ends the cell")]
    public void Format_UnclosedBacktick_IsText()
    {
        Assert.Equal(
            "| `a‸  | b   |\n| --- | --- |",
            Format("| `a‸ | b |\n|---|---|"));
    }

    [Fact(DisplayName = "Alignment colons are kept, and each cell is padded on the side its alignment leaves free")]
    public void Format_KeepsAlignment()
    {
        Assert.Equal(
            "| a‸         |   b |  c  | d   |\n| :-------- | --: | :-: | --- |\n| long text |   x |  y  | z   |",
            Format("| a‸ | b | c | d |\n|:-|-:|:-:|-|\n| long text | x | y | z |"));
    }

    [Fact(DisplayName = "Wide characters count as two columns, so a table of Chinese text lines up")]
    public void Format_WideCharacters_CountTwice()
    {
        Assert.Equal(
            "| 名稱‸ | b      |\n| ---- | ------ |\n| abc  | 中文字 |",
            Format("| 名稱‸ | b |\n|---|---|\n| abc | 中文字 |"));
    }

    [Fact(DisplayName = "Bars are added at the ends of every row, and a short row gets empty cells")]
    public void Format_AddsBarsAndCells()
    {
        Assert.Equal(
            "| a‸   | b   |\n| --- | --- |\n| 1   |     |",
            Format("a‸ | b\n--|--\n1 |"));
    }

    [Theory(DisplayName = "Aligning keeps the selection in the text it was in")]
    [InlineData("| a | bb‸b |\n|-|-|", "| a   | bb‸b |\n| --- | --- |")]
    [InlineData("|a|«bb»b|\n|-|-|", "| a   | «bb»b |\n| --- | --- |")]
    [InlineData("‸|a|b|\n|-|-|", "| ‸a   | b   |\n| --- | --- |")]
    [InlineData("|a|b|  ‸\n|-|-|", "| a   | b‸   |\n| --- | --- |")]
    public void Format_KeepsSelection(string before, string after)
    {
        Assert.Equal(after, Format(before));
    }

    [Fact(DisplayName = "The text around the table, its indent and its line breaks are kept")]
    public void Format_KeepsSurroundings()
    {
        Assert.Equal(
            "before\n\n  | a‸   | b   |\r\n  | --- | --- |\r\n  | c   | d   |\n\nafter",
            Format("before\n\n  |a‸|b|\r\n  |-|-|\r\n  |c|d|\n\nafter"));
    }

    [Fact(DisplayName = "Moving in a table already aligned changes no text, only the selection")]
    public void Tab_AlignedTable_OnlySelects()
    {
        var (text, start, length) = Parse("| a‸   | b   |\n| --- | --- |");

        var edit = MarkdownFormatter.MoveTableCell(text, start, length, backward: false);

        Assert.NotNull(edit);
        Assert.Equal((0, ""), (edit.Value.Length, edit.Value.Text));
        Assert.Equal((8, 1), (edit.Value.SelectionStart, edit.Value.SelectionLength));
    }

    [Theory(DisplayName = "Outside a pipe table, or with a selection across lines, the keys do what they always do")]
    [InlineData("plain ‸text")]
    [InlineData("| a‸ | b |\n| c | d |")]
    [InlineData("a | b‸\n\n|---|---|")]
    [InlineData("text | with‸ bar\n| a | b |\n|---|---|")]
    [InlineData("```\n| a‸ | b |\n|---|---|\n```")]
    [InlineData("~~~~\n```\n| a‸ | b |\n|---|---|\n~~~~~")]
    [InlineData("> | a‸ | b |\n> |---|---|")]
    [InlineData("| «a | b |\n|---|---|\n| c» | d |")]
    [InlineData("| a | b |\n|---|---|\n\nnext ‸line")]
    [InlineData("‸")]
    public void Tab_OutsideTable_IsNull(string before)
    {
        var (text, start, length) = Parse(before);

        Assert.Null(MarkdownFormatter.MoveTableCell(text, start, length, backward: false));
        if (!before.Contains('«', StringComparison.Ordinal))
        {
            Assert.Null(MarkdownFormatter.FormatTable(text, start, length));
        }
    }

    [Fact(DisplayName = "A table after a closed fence is a table")]
    public void Tab_AfterClosedFence_IsTable()
    {
        Assert.Equal(
            "```\ncode\n```\n\n| a   | «b»   |\n| --- | --- |",
            Tab("```\ncode\n```\n\n| a‸ | b |\n|---|---|"));
    }

    [Theory(DisplayName = "The width of a text in a monospaced font counts wide characters twice and marks not at all")]
    [InlineData("abc", 3)]
    [InlineData("中文", 4)]
    [InlineData("한글", 4)]
    [InlineData("かなカナ", 8)]
    [InlineData("ｶﾅ", 2)]
    [InlineData("ＡＢ", 4)]
    [InlineData("、。", 4)]
    [InlineData("é", 1)]
    [InlineData("😀", 2)]
    [InlineData("a‍b", 2)]
    [InlineData("𠀀", 2)]
    [InlineData("", 0)]
    public void MonospaceWidth_Of(string text, int width)
    {
        Assert.Equal(width, MonospaceWidth.Of(text));
    }
}

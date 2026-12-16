using Polhem.Markdown.Editing;

namespace Polhem.Markdown.UnitTests.Editing;

/// <summary>
/// The texts here mark the caret with <c>‸</c> or the selection with <c>«»</c>, and each test lists the text that every
/// expansion selects in turn, up to the whole text.
/// </summary>
public class SelectionScopesTests
{
    private static List<string> Steps(string marked)
    {
        var (text, start, length) = MarkdownFormatterTests.Parse(marked);
        var steps = new List<string>();
        while (SelectionScopes.Expand(text, start, length) is var (nextStart, nextLength))
        {
            Assert.True(nextStart <= start && nextStart + nextLength >= start + length && nextLength > length);
            steps.Add(text.Substring(nextStart, nextLength));
            (start, length) = (nextStart, nextLength);
        }
        return steps;
    }

    [Fact(DisplayName = "A caret in a paragraph grows to the word, the sentence across a line break, the paragraph and the text")]
    public void Paragraph()
    {
        const string Text = "Polhem MD reads Markdown. It works off‸line,\nand with your own model.\n\nAnother paragraph.\n";

        Assert.Equal(
            [
                "offline",
                "It works offline,\nand with your own model.",
                "Polhem MD reads Markdown. It works offline,\nand with your own model.",
                Text.Replace("‸", "", StringComparison.Ordinal),
            ],
            Steps(Text));
    }

    [Fact(DisplayName = "Chinese text ends a sentence at a full stop without a space after it")]
    public void ChineseSentence()
    {
        Assert.Equal(
            ["它可以離線使用", "它可以離線使用，\n也能接上你的模型。", "Polhem MD 是閱讀器。它可以離線使用，\n也能接上你的模型。"],
            Steps("Polhem MD 是閱讀器。它可以離‸線使用，\n也能接上你的模型。"));
    }

    [Fact(DisplayName = "A list item grows to the item, the list and then the section it is in")]
    public void ListInSection()
    {
        const string Text = "# Title\n\n## Install\n\n- one ‸item\n- two\n\n## Next\n\nText.\n";

        Assert.Equal(
            [
                "item",
                "one item",
                "- one item",
                "- one item\n- two",
                "## Install\n\n- one item\n- two",
                Text.Replace("‸", "", StringComparison.Ordinal).TrimEnd(),
                Text.Replace("‸", "", StringComparison.Ordinal),
            ],
            Steps(Text));
    }

    [Fact(DisplayName = "A code block grows from its code to the block with its fences")]
    public void CodeBlock()
    {
        Assert.Equal(
            ["value", "var value = 1;\nreturn value;", "```cs\nvar value = 1;\nreturn value;\n```", "Intro.\n\n```cs\nvar value = 1;\nreturn value;\n```\n"],
            Steps("Intro.\n\n```cs\nvar val‸ue = 1;\nreturn value;\n```\n"));
    }

    [Fact(DisplayName = "A quote grows from its paragraph to the whole quote")]
    public void Quote()
    {
        Assert.Equal(
            ["quoted", "A quoted line.", "> A quoted line.", "> A quoted line.\n\nAfter.\n"],
            Steps("> A quo‸ted line.\n\nAfter.\n"));
    }

    [Fact(DisplayName = "A cell of a table grows to its row and then the table")]
    public void Table()
    {
        var steps = Steps("| Name | Size |\n| --- | --- |\n| one | sm‸all |\n| two | large |\n");

        Assert.Equal("small", steps[0]);
        Assert.Contains("| one | small |", steps);
        Assert.Contains("| Name | Size |\n| --- | --- |\n| one | small |\n| two | large |", steps);
    }

    [Fact(DisplayName = "A section grows to the section of the higher heading it is under")]
    public void NestedSections()
    {
        const string Text = "## Install\n\n### macOS\n\nOpen ‸it.\n\n### Windows\n\nRun it.\n\n## Use\n";
        var steps = Steps(Text);

        Assert.Equal(
            ["it", "Open it.", "### macOS\n\nOpen it.", "## Install\n\n### macOS\n\nOpen it.\n\n### Windows\n\nRun it."],
            steps.Take(4));
    }

    [Fact(DisplayName = "A scope the same as the selection is passed over")]
    public void SkipsEqualScopes()
    {
        Assert.Equal(["Two words.", "One. Two words."], Steps("One. «Two» words."));
        Assert.Equal(["One. Two words."], Steps("One. «Two words.»"));
    }

    [Fact(DisplayName = "A selection across two sentences grows to the paragraph")]
    public void AcrossSentences()
    {
        Assert.Equal(["One. Two.", "One. Two.\n\nThree.\n"], Steps("O«ne. Tw»o.\n\nThree.\n"));
    }

    [Fact(DisplayName = "The whole text grows no further, and an empty text has nothing to grow to")]
    public void WholeText()
    {
        Assert.Null(SelectionScopes.Expand("one", 0, 3));
        Assert.Null(SelectionScopes.Expand(string.Empty, 0, 0));
    }

    [Fact(DisplayName = "A caret between two spaces grows to the sentence")]
    public void CaretBetweenWords()
    {
        Assert.Equal("One  two.", Steps("One ‸ two.")[0]);
    }

    [Fact(DisplayName = "A range outside the text is refused")]
    public void OutOfRange()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => SelectionScopes.Expand("one", 2, 2));
    }
}

using Markdig.Parsers;
using Markdig.Syntax;

namespace Polhem.Markdown.FrontMatter;

/// <summary>
/// Reads <see cref="TomlFrontMatterBlock"/>: a line of exactly <c>+++</c> that starts the text, up to the next such line.
/// Without a closing line the opening one is not front matter, and the text reads as it did before.
/// </summary>
internal sealed class TomlFrontMatterParser : BlockParser
{
    public TomlFrontMatterParser()
    {
        OpeningCharacters = ['+'];
    }

    public override BlockState TryOpen(BlockProcessor processor)
    {
        if (processor.IsCodeIndent || processor.Start != 0 || processor.CurrentContainer is not MarkdownDocument)
        {
            return BlockState.None;
        }
        var line = processor.Line;
        if (!IsFence(line.Text, line.Start, line.End + 1) || !HasClosingFence(line.Text, line.End + 1))
        {
            return BlockState.None;
        }
        processor.NewBlocks.Push(new TomlFrontMatterBlock(this)
        {
            Column = processor.Column,
            Span = new SourceSpan(line.Start, line.End),
        });
        return BlockState.ContinueDiscard;
    }

    public override BlockState TryContinue(BlockProcessor processor, Block block)
    {
        var line = processor.Line;
        if (processor.Column == 0 && IsFence(line.Text, line.Start, line.End + 1))
        {
            block.UpdateSpanEnd(line.End);
            return BlockState.BreakDiscard;
        }

        // The whole line is TOML, its indentation included.
        processor.GoToColumn(processor.ColumnBeforeIndent);
        return BlockState.Continue;
    }

    /// <summary>Whether the text from <paramref name="start"/> to <paramref name="end"/> is <c>+++</c> and white space.</summary>
    private static bool IsFence(string text, int start, int end)
    {
        if (end - start < 3 || string.CompareOrdinal(text, start, "+++", 0, 3) != 0)
        {
            return false;
        }
        for (var index = start + 3; index < end; index++)
        {
            if (text[index] is not (' ' or '\t' or '\r' or '\n'))
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>Whether a line after the one that ends at <paramref name="from"/> closes the front matter.</summary>
    private static bool HasClosingFence(string text, int from)
    {
        var start = text.IndexOf('\n', from);
        while (start >= 0 && start < text.Length)
        {
            start++;
            var end = text.IndexOf('\n', start);
            if (IsFence(text, start, end < 0 ? text.Length : end))
            {
                return true;
            }
            start = end;
        }
        return false;
    }
}

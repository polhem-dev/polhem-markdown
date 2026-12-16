using Markdig.Extensions.Tables;
using Markdig.Syntax;

namespace Polhem.Markdown.Editing;

/// <summary>
/// The ranges a selection grows through when it is expanded along the structure of a Markdown text: the word, the
/// sentence, each block around it, each section, and the whole text.
/// </summary>
internal static class SelectionScopes
{
    /// <summary>Characters that end a sentence wherever they are, as in Chinese and Japanese.</summary>
    private const string WideSentenceEnds = "。！？";

    /// <summary>Characters that end a sentence when a space, a line break or the end of the text follows.</summary>
    private const string SentenceEnds = ".!?";

    /// <summary>
    /// The smallest range that contains the selection of <paramref name="length"/> characters from
    /// <paramref name="start"/> and is larger than it, or <see langword="null"/> when the selection is the whole text.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The range is not within the text.</exception>
    public static (int Start, int Length)? Expand(string text, int start, int length)
    {
        TextRanges.Check(start, length, text.Length);
        var end = start + length;
        (int Start, int Length)? smallest = null;
        foreach (var (scopeStart, scopeEnd) in Candidates(text, start, end))
        {
            if (scopeStart <= start && scopeEnd >= end && scopeEnd - scopeStart > length
                && (smallest is not { } found || scopeEnd - scopeStart < found.Length))
            {
                smallest = (scopeStart, scopeEnd - scopeStart);
            }
        }
        return smallest;
    }

    /// <summary>Every range that may contain the selection, as start and end offsets, in no order.</summary>
    private static IEnumerable<(int Start, int End)> Candidates(string text, int start, int end)
    {
        if (Word(text, start, end) is { } word)
        {
            yield return word;
        }
        var document = MarkdownParser.Parse(text);
        if (document is not null)
        {
            var innermost = Innermost(document, start, end);
            if (innermost is ParagraphBlock paragraph && Sentence(text, Range(paragraph), start, end) is { } sentence)
            {
                yield return sentence;
            }
            if (innermost is FencedCodeBlock { Lines.Count: > 0 } code)
            {
                var lines = code.Lines.Lines;
                yield return (lines[0].Slice.Start, lines[code.Lines.Count - 1].Slice.End + 1);
            }
            // NOTE: a container's span may take the line break after its last line, which a section, trimmed, would not
            // reach, so blocks are trimmed the same way.
            for (Block? block = innermost; block is not null and not MarkdownDocument; block = block.Parent)
            {
                var (blockStart, blockEnd) = block is TableRow ? Lines(text, Range(block)) : Range(block);
                yield return Trim(text, blockStart, blockEnd);
            }
            foreach (var section in Sections(text, document))
            {
                yield return section;
            }
        }
        yield return (0, text.Length);
    }

    /// <summary>The run of letters and digits around the selection, when the selection is within one.</summary>
    private static (int Start, int End)? Word(string text, int start, int end)
    {
        for (var i = start; i < end; i++)
        {
            if (!IsWordCharacter(text[i]))
            {
                return null;
            }
        }
        var wordStart = start;
        while (wordStart > 0 && IsWordCharacter(text[wordStart - 1]))
        {
            wordStart--;
        }
        var wordEnd = end;
        while (wordEnd < text.Length && IsWordCharacter(text[wordEnd]))
        {
            wordEnd++;
        }
        return wordEnd > wordStart ? (wordStart, wordEnd) : null;
    }

    private static bool IsWordCharacter(char c) => char.IsLetterOrDigit(c) || c == '_' || char.IsSurrogate(c);

    /// <summary>
    /// The sentence of the paragraph at <paramref name="paragraph"/> that contains the selection, across the paragraph's
    /// line breaks, without the spaces around it.
    /// </summary>
    private static (int Start, int End)? Sentence(string text, (int Start, int End) paragraph, int start, int end)
    {
        var sentenceStart = paragraph.Start;
        for (var i = paragraph.Start; i < paragraph.End; i++)
        {
            if (!EndsSentence(text, i, paragraph.End))
            {
                continue;
            }
            var sentenceEnd = i + 1;
            if (sentenceEnd >= end && sentenceStart <= start)
            {
                return Trim(text, sentenceStart, sentenceEnd);
            }
            if (sentenceEnd > start)
            {
                // The selection spans more than one sentence.
                return null;
            }
            sentenceStart = sentenceEnd;
        }
        return sentenceStart <= start ? Trim(text, sentenceStart, paragraph.End) : null;
    }

    private static bool EndsSentence(string text, int index, int limit) =>
        WideSentenceEnds.Contains(text[index], StringComparison.Ordinal)
        || (SentenceEnds.Contains(text[index], StringComparison.Ordinal) && (index + 1 >= limit || char.IsWhiteSpace(text[index + 1])));

    private static (int Start, int End) Trim(string text, int start, int end)
    {
        while (start < end && char.IsWhiteSpace(text[start]))
        {
            start++;
        }
        while (end > start && char.IsWhiteSpace(text[end - 1]))
        {
            end--;
        }
        return (start, end);
    }

    /// <summary>The deepest block that contains the selection, or <see langword="null"/> when no block does.</summary>
    private static Block? Innermost(ContainerBlock container, int start, int end)
    {
        foreach (var child in container)
        {
            var (childStart, childEnd) = Range(child);
            if (childStart <= start && childEnd >= end)
            {
                return child is ContainerBlock inner ? Innermost(inner, start, end) ?? child : child;
            }
        }
        return null;
    }

    /// <summary>The range of a block's source: Markdig's span ends on its last character rather than after it.</summary>
    private static (int Start, int End) Range(Block block) => (block.Span.Start, block.Span.End + 1);

    /// <summary>The whole lines a range is on: a table row's span leaves out the bars at its ends.</summary>
    private static (int Start, int End) Lines(string text, (int Start, int End) range)
    {
        var lineStart = range.Start == 0 ? 0 : text.LastIndexOf('\n', range.Start - 1) + 1;
        var lineEnd = text.IndexOf('\n', range.End);
        return (lineStart, lineEnd < 0 ? text.Length : lineEnd);
    }

    /// <summary>
    /// The sections of the text: each heading at the top of the document with what follows it up to the next heading of
    /// the same or a higher level, without the blank lines at the end.
    /// </summary>
    private static IEnumerable<(int Start, int End)> Sections(string text, MarkdownDocument document)
    {
        var headings = document.OfType<HeadingBlock>().ToList();
        for (var i = 0; i < headings.Count; i++)
        {
            var heading = headings[i];
            var next = headings.Skip(i + 1).FirstOrDefault(h => h.Level <= heading.Level);
            var sectionEnd = next?.Span.Start ?? text.Length;
            yield return Trim(text, heading.Span.Start, sectionEnd);
        }
    }
}

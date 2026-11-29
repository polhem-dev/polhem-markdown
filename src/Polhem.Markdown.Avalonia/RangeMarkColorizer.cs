using AvaloniaEdit.Document;
using AvaloniaEdit.Rendering;

namespace Polhem.Markdown.Avalonia;

/// <summary>
/// Draws the text of the host's <see cref="MarkdownRangeMarkStyle.Foreground"/> marks in their brushes, over the syntax
/// colours, which <see cref="SyntaxColorizer"/> sets before it.
/// </summary>
/// <param name="marks">The editor's marks, of every style.</param>
internal sealed class RangeMarkColorizer(TextSegmentCollection<RangeMarkSegment> marks) : DocumentColorizingTransformer
{
    /// <inheritdoc/>
    protected override void ColorizeLine(DocumentLine line)
    {
        if (marks.Count == 0)
        {
            return;
        }

        // In the order the marks were added, so the one added last is applied last and wins.
        var found = marks.FindOverlappingSegments(line.Offset, line.Length)
            .Where(segment => segment.Mark.Style == MarkdownRangeMarkStyle.Foreground && segment.Length > 0)
            .OrderBy(segment => segment.Mark.Sequence);
        foreach (var segment in found)
        {
            var start = Math.Max(segment.StartOffset, line.Offset);
            var end = Math.Min(segment.EndOffset, line.EndOffset);
            if (start < end)
            {
                var brush = segment.Mark.Brush;
                ChangeLinePart(start, end, element => element.TextRunProperties.SetForegroundBrush(brush));
            }
        }
    }
}

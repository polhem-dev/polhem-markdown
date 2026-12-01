using System.Text;
using System.Text.RegularExpressions;

namespace Polhem.Markdown.Editing;

// Pipe tables: Tab and Shift+Tab move between the cells, and the table is aligned as they do.
internal static partial class MarkdownFormatter
{
    /// <summary>The fewest columns a column takes: the three a delimiter cell needs.</summary>
    private const int MinimumColumnWidth = 3;

    /// <summary>
    /// The edit for Tab (<paramref name="backward"/> <see langword="false"/>) or Shift+Tab in a pipe table: the table
    /// aligned, and the text of the next or the previous cell selected. Tab in the last cell adds a row and goes to its
    /// first cell. <see langword="null"/> when the caret is not in a pipe table, or the selection spans lines, so the keys
    /// do what they always do.
    /// </summary>
    /// <remarks>
    /// The cells are visited in reading order, the header's first and the delimiter row's never. Shift+Tab in the first
    /// cell of the header stays there. The table is aligned as <see cref="FormatTable"/> aligns it.
    /// </remarks>
    public static MarkdownEdit? MoveTableCell(string text, int selectionStart, int selectionLength, bool backward)
    {
        ArgumentNullException.ThrowIfNull(text);
        var start = Math.Clamp(selectionStart, 0, text.Length);
        var end = Math.Clamp(selectionStart + selectionLength, start, text.Length);
        if (FindTable(text, start) is not { } table)
        {
            return null;
        }
        var (row, column, _) = Locate(table, start);
        var line = table[row].Line;
        if (end > line.Start + line.Text.Length)
        {
            return null;
        }

        var columns = table.Max(other => other.Cells.Count);
        (int Row, int Column) target = (row, column) switch
        {
            (1, _) => backward ? (0, columns - 1) : (2, 0),
            _ when backward && column > 0 => (row, column - 1),
            (0, _) when backward => (0, 0),
            _ when backward => (row == 2 ? 0 : row - 1, columns - 1),
            _ when column < columns - 1 => (row, column + 1),
            _ => (row == 0 ? 2 : row + 1, 0),
        };
        var last = table[^1].Line;
        var aligned = Align(table, target.Row == table.Count ? LineBreak(text, last) : null);
        var regionStart = table[0].Line.Start;
        return Narrow(
            text, regionStart, last.Start + last.Text.Length - regionStart, aligned.Text,
            regionStart + aligned.CellStarts[target.Row][target.Column], aligned.CellLengths[target.Row][target.Column]);
    }

    /// <summary>
    /// Aligns the pipe table the caret is in: every row gets a bar at each end and its cells are padded so the bars line
    /// up, and the delimiter row is drawn again to the columns' widths, keeping each column's alignment colons.
    /// <see langword="null"/> when the caret is not in a pipe table.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A cell is padded on the side its column's alignment leaves free, and a column is at least three wide. Width counts
    /// a wide character, such as a Chinese one, as two columns, so the table lines up in a monospaced font. A row with
    /// fewer cells than the widest gets empty ones; no cell's text changes.
    /// </para>
    /// <para>
    /// A bar escaped with a backslash, or inside inline code, is part of the cell's text, as the viewers read it. A table
    /// inside a fenced code block is not a table.
    /// </para>
    /// <para>The selection keeps to the text it was in.</para>
    /// </remarks>
    public static MarkdownEdit? FormatTable(string text, int selectionStart, int selectionLength)
    {
        ArgumentNullException.ThrowIfNull(text);
        var start = Math.Clamp(selectionStart, 0, text.Length);
        var end = Math.Clamp(selectionStart + selectionLength, start, text.Length);
        if (FindTable(text, start) is not { } table)
        {
            return null;
        }
        var aligned = Align(table, null);
        var regionStart = table[0].Line.Start;
        var regionEnd = table[^1].Line.Start + table[^1].Line.Text.Length;
        int Map(int offset)
        {
            if (offset > regionEnd)
            {
                return offset - (regionEnd - regionStart) + aligned.Text.Length;
            }
            var (row, column, into) = Locate(table, offset);
            return regionStart + aligned.CellStarts[row][column] + Math.Min(into, aligned.CellLengths[row][column]);
        }
        var newStart = Map(start);
        var newEnd = Math.Max(newStart, Map(end));
        return Narrow(text, regionStart, regionEnd - regionStart, aligned.Text, newStart, newEnd - newStart);
    }

    /// <summary>
    /// The pipe table the line holding <paramref name="offset"/> belongs to, header first and delimiter row second, or
    /// <see langword="null"/>.
    /// </summary>
    /// <remarks>
    /// A table is a header row followed at once by a delimiter row, and the rows below them up to the first line that is
    /// blank or has no bar. Lines with bars just above the header are not part of it.
    /// </remarks>
    private static List<TableRow>? FindTable(string text, int offset)
    {
        var line = LineAt(text, offset);
        if (TableRowAt(line) is not { } current)
        {
            return null;
        }
        var rows = new List<TableRow> { current };
        var caret = 0;
        for (var above = line; above.Start > 0 && TableRowAt(LineAt(text, above.Start - 1)) is { } row; above = row.Line)
        {
            rows.Insert(0, row);
            caret++;
        }
        for (var below = line; below.Break.Length > 0 && TableRowAt(LineAt(text, below.Start + below.Text.Length + below.Break.Length)) is { } row; below = row.Line)
        {
            rows.Add(row);
        }

        var header = -1;
        for (var index = 0; index + 1 < rows.Count && header < 0; index++)
        {
            if (!IsDelimiterRow(rows[index]) && IsDelimiterRow(rows[index + 1]))
            {
                header = index;
            }
        }
        if (header < 0 || caret < header || InFencedCode(text, rows[header].Line.Start))
        {
            return null;
        }
        return rows.GetRange(header, rows.Count - header);
    }

    /// <summary>The line as a row of a table, or <see langword="null"/> when it is blank or has no bar between cells.</summary>
    private static TableRow? TableRowAt(Line line) =>
        IsText(line.Text) && SplitRow(line.Text) is { } cells ? new TableRow(line, cells) : null;

    /// <summary>
    /// The cells of a row, split at the bars that are neither escaped nor in inline code, or <see langword="null"/> when
    /// there is no such bar. The bars that open and close a row have no cell outside them.
    /// </summary>
    private static List<TableCell>? SplitRow(string line)
    {
        var bars = new List<int>();
        for (var index = 0; index < line.Length;)
        {
            switch (line[index])
            {
                case '\\':
                    index += 2;
                    break;
                case '`':
                    var run = Run(line, index, line.Length, '`', forward: true);
                    var closing = ClosingBackticks(line, index + run, run);
                    index = closing < 0 ? index + run : closing + run;
                    break;
                case '|':
                    bars.Add(index++);
                    break;
                default:
                    index++;
                    break;
            }
        }
        if (bars.Count == 0)
        {
            return null;
        }

        var cells = new List<TableCell>();
        for (var index = 0; index <= bars.Count; index++)
        {
            var from = index == 0 ? 0 : bars[index - 1] + 1;
            var to = index == bars.Count ? line.Length : bars[index];
            var textStart = from;
            var textEnd = to;
            while (textStart < textEnd && char.IsWhiteSpace(line[textStart]))
            {
                textStart++;
            }
            while (textEnd > textStart && char.IsWhiteSpace(line[textEnd - 1]))
            {
                textEnd--;
            }
            if (textStart == textEnd)
            {
                if (index == 0 || index == bars.Count)
                {
                    continue;
                }

                // An empty cell's text is after the space that follows its bar.
                textStart = textEnd = Math.Min(from + 1, to);
            }
            cells.Add(new TableCell(from, to, textStart, textEnd));
        }
        return cells.Count > 0 ? cells : null;
    }

    /// <summary>Where the next run of exactly <paramref name="length"/> backticks starts, from <paramref name="from"/>, or -1.</summary>
    private static int ClosingBackticks(string line, int from, int length)
    {
        for (var index = from; index < line.Length;)
        {
            if (line[index] != '`')
            {
                index++;
                continue;
            }
            var run = Run(line, index, line.Length, '`', forward: true);
            if (run == length)
            {
                return index;
            }
            index += run;
        }
        return -1;
    }

    private static bool IsDelimiterRow(TableRow row) =>
        row.Cells.All(cell => DelimiterCellRegex().IsMatch(row.Line.Text.AsSpan(cell.TextStart, cell.TextEnd - cell.TextStart)));

    /// <summary>Whether the line at <paramref name="lineStart"/> is inside a fenced code block.</summary>
    private static bool InFencedCode(string text, int lineStart)
    {
        var fence = "";
        for (var offset = 0; offset < lineStart;)
        {
            var line = LineAt(text, offset);
            if (FenceRegex().Match(line.Text) is { Success: true } match)
            {
                var run = match.Groups["fence"].Value;
                if (fence.Length == 0)
                {
                    fence = run;
                }
                else if (run[0] == fence[0] && run.Length >= fence.Length && !IsText(line.Text[match.Length..]))
                {
                    fence = "";
                }
            }
            if (line.Break.Length == 0)
            {
                break;
            }
            offset = line.Start + line.Text.Length + line.Break.Length;
        }
        return fence.Length > 0;
    }

    /// <summary>
    /// Which row of <paramref name="table"/> holds <paramref name="offset"/>, which of its cells, and how far into the
    /// cell's text, kept within it.
    /// </summary>
    private static (int Row, int Column, int Into) Locate(List<TableRow> table, int offset)
    {
        var row = table.FindLastIndex(other => other.Line.Start <= offset);
        var cells = table[row].Cells;
        var local = offset - table[row].Line.Start;
        var column = 0;
        while (column < cells.Count - 1 && local > cells[column].End)
        {
            column++;
        }
        var cell = cells[column];
        return (row, column, Math.Clamp(local - cell.TextStart, 0, cell.TextEnd - cell.TextStart));
    }

    /// <summary>
    /// The text of <paramref name="table"/> aligned, with a row of empty cells added after it when
    /// <paramref name="newRowBreak"/>, the line break before that row, is given, and where each cell's text is in it.
    /// </summary>
    private static AlignedTable Align(List<TableRow> table, string? newRowBreak)
    {
        var columns = table.Max(row => row.Cells.Count);
        var alignments = new (bool Left, bool Right)[columns];
        for (var column = 0; column < table[1].Cells.Count; column++)
        {
            var dashes = CellText(table[1], column);
            alignments[column] = (dashes.StartsWith(':'), dashes.EndsWith(':'));
        }
        var widths = new int[columns];
        Array.Fill(widths, MinimumColumnWidth);
        foreach (var row in table.Where((_, index) => index != 1))
        {
            for (var column = 0; column < row.Cells.Count; column++)
            {
                widths[column] = Math.Max(widths[column], MonospaceWidth.Of(CellText(row, column)));
            }
        }

        var header = table[0].Line.Text;
        var indent = header[..(header.Length - header.TrimStart().Length)];
        var count = table.Count + (newRowBreak is null ? 0 : 1);
        var builder = new StringBuilder();
        var starts = new int[count][];
        var lengths = new int[count][];
        for (var row = 0; row < count; row++)
        {
            if (row > 0)
            {
                builder.Append(row < table.Count ? table[row - 1].Line.Break : newRowBreak);
            }
            builder.Append(indent).Append('|');
            starts[row] = new int[columns];
            lengths[row] = new int[columns];
            for (var column = 0; column < columns; column++)
            {
                var (left, right) = alignments[column];
                var cell = row == 1
                    ? (left ? ":" : "-") + new string('-', widths[column] - 2) + (right ? ":" : "-")
                    : row < table.Count ? CellText(table[row], column) : "";
                var padding = widths[column] - MonospaceWidth.Of(cell);
                var before = right ? (left ? padding / 2 : padding) : 0;
                builder.Append(' ').Append(' ', before);
                starts[row][column] = builder.Length;
                lengths[row][column] = cell.Length;
                builder.Append(cell).Append(' ', padding - before).Append(" |");
            }
        }
        return new AlignedTable(builder.ToString(), starts, lengths);
    }

    private static string CellText(TableRow row, int column) =>
        column < row.Cells.Count ? row.Line.Text[row.Cells[column].TextStart..row.Cells[column].TextEnd] : "";

    /// <summary>
    /// The edit that replaces <paramref name="length"/> characters at <paramref name="start"/> with
    /// <paramref name="replacement"/>, narrowed to the part that changes, so the text around it, and the marks on it, are
    /// left alone. With no change, it only selects.
    /// </summary>
    private static MarkdownEdit Narrow(string text, int start, int length, string replacement, int selectionStart, int selectionLength)
    {
        var shortest = Math.Min(length, replacement.Length);
        var head = 0;
        while (head < shortest && text[start + head] == replacement[head])
        {
            head++;
        }
        var tail = 0;
        while (tail < shortest - head && text[start + length - 1 - tail] == replacement[^(tail + 1)])
        {
            tail++;
        }

        // A surrogate pair stays whole on either side of the change.
        if (head > 0 && char.IsHighSurrogate(replacement[head - 1]))
        {
            head--;
        }
        if (tail > 0 && char.IsLowSurrogate(replacement[^tail]))
        {
            tail--;
        }
        return new MarkdownEdit(
            start + head, length - head - tail, replacement[head..^tail], selectionStart, selectionLength);
    }

    [GeneratedRegex(@"^:?-+:?$")]
    private static partial Regex DelimiterCellRegex();

    [GeneratedRegex(@"^ {0,3}(?<fence>`{3,}|~{3,})")]
    private static partial Regex FenceRegex();

    /// <summary>A row of a pipe table: its line and its cells.</summary>
    private sealed record TableRow(Line Line, List<TableCell> Cells);

    /// <summary>
    /// A cell of a row, as offsets in its line: the stretch between its bars, from <see cref="Start"/> to
    /// <see cref="End"/>, and its text within that, without the white space around it.
    /// </summary>
    private readonly record struct TableCell(int Start, int End, int TextStart, int TextEnd);

    /// <summary>A table aligned: its text, and where the text of each cell is in it, by row and column.</summary>
    private sealed record AlignedTable(string Text, int[][] CellStarts, int[][] CellLengths);
}

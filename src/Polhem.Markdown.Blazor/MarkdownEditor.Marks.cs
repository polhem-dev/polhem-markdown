using System.Text.RegularExpressions;
using Polhem.Markdown.Editing;

namespace Polhem.Markdown.Blazor;

// Marks the host draws over ranges of the source, such as the text a command changed.
public partial class MarkdownEditor
{
    /// <summary>The marks, in the order they were added, moved with every edit the module sends.</summary>
    private readonly List<MarkdownRangeMark> _marks = [];

    private int _markIds;

    /// <summary>Gets the marks in the editor, in the order their ranges start.</summary>
    public IReadOnlyList<MarkdownRangeMark> Marks =>
        [.. _marks.OrderBy(mark => mark.TextStart).ThenBy(mark => mark.Id)];

    /// <summary>
    /// Marks <paramref name="length"/> characters from <paramref name="start"/>, drawn in <paramref name="style"/> with
    /// <paramref name="color"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The mark moves with the text as it is edited, by the user or from code. Text typed inside the range is part of it;
    /// text inserted where the range starts or ends is not. When all of the range's text is deleted, the mark goes with
    /// it, and undoing the deletion does not bring it back. Setting <see cref="Markdown"/> removes every mark.
    /// </para>
    /// <para>
    /// Marks are drawn under the text and the selection, and do not change the syntax colors. Marks may overlap; one added
    /// later is drawn over those added before it. The script module draws them, so an editor rendered statically shows
    /// none.
    /// </para>
    /// </remarks>
    /// <param name="start">Where the range starts, as an offset in <see cref="Markdown"/>.</param>
    /// <param name="length">How many UTF-16 code units the range covers: at least 1.</param>
    /// <param name="style">How the mark is drawn.</param>
    /// <param name="color">
    /// A CSS color, such as <c>#ffd70080</c>, <c>rgb(255 215 0 / 50%)</c> or <c>var(--my-mark)</c>. It may hold letters,
    /// digits, spaces and <c># ( ) , . % / + -</c>.
    /// </param>
    /// <param name="owner">
    /// A key that groups the mark with others, so <see cref="ClearMarks(object)"/> removes them together, or
    /// <see langword="null"/> for none.
    /// </param>
    /// <returns>The mark, which tells where its range is as the text changes.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="color"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The range is not within the text, its length is 0, or <paramref name="style"/> is not defined.
    /// </exception>
    /// <exception cref="ArgumentException"><paramref name="color"/> is empty or holds another character.</exception>
    public MarkdownRangeMark AddMark(int start, int length, MarkdownRangeMarkStyle style, string color, object? owner = null)
    {
        ArgumentNullException.ThrowIfNull(color);
        TextRanges.Check(start, length, HostLength);
        ArgumentOutOfRangeException.ThrowIfZero(length);
        if (!Enum.IsDefined(style))
        {
            throw new ArgumentOutOfRangeException(nameof(style), style, "The style is not defined.");
        }
        if (!CssColor().IsMatch(color))
        {
            throw new ArgumentException("The color holds a character a CSS color in a mark may not.", nameof(color));
        }
        var mark = new MarkdownRangeMark(
            this, ++_markIds, ToTextareaOffset(start), ToTextareaOffset(start + length), style, color, owner);
        _marks.Add(mark);
        _ = CallModuleAsync("addMark", _root, mark.Id, _version, mark.TextStart, mark.TextEnd, (int)style, color);
        return mark;
    }

    /// <summary>Removes <paramref name="mark"/> from the editor.</summary>
    /// <param name="mark">The mark to remove.</param>
    /// <returns>Whether the mark was in the editor.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="mark"/> is <see langword="null"/>.</exception>
    public bool RemoveMark(MarkdownRangeMark mark)
    {
        ArgumentNullException.ThrowIfNull(mark);
        if (!_marks.Contains(mark))
        {
            return false;
        }
        RemoveMarks([mark], sendIds: true);
        return true;
    }

    /// <summary>Removes every mark from the editor.</summary>
    public void ClearMarks()
    {
        if (_marks.Count == 0)
        {
            return;
        }
        RemoveMarks([.. _marks], sendIds: false);
        _ = CallModuleAsync("removeMarks", _root, null);
    }

    /// <summary>Removes the marks grouped under <paramref name="owner"/>, and leaves the others.</summary>
    /// <param name="owner">The key the marks were added with, compared with <see cref="object.Equals(object?)"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="owner"/> is <see langword="null"/>.</exception>
    public void ClearMarks(object owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        RemoveMarks([.. _marks.Where(mark => Equals(mark.Owner, owner))], sendIds: true);
    }

    /// <summary>Moves the marks with a part of an edit the module sent, before the text changes.</summary>
    private void MoveMarks(int start, int removed, int inserted)
    {
        foreach (var mark in _marks)
        {
            mark.Move(start, removed, inserted);
        }
    }

    /// <summary>
    /// Removes the marks whose text was all deleted, once an edit ends. The module drops its copies of them by itself.
    /// </summary>
    private void RemoveEmptyMarks() =>
        RemoveMarks([.. _marks.Where(mark => mark.TextEnd <= mark.TextStart)], sendIds: false);

    private void RemoveMarks(List<MarkdownRangeMark> removed, bool sendIds)
    {
        if (removed.Count == 0)
        {
            return;
        }
        foreach (var mark in removed)
        {
            mark.MarkRemoved();
            _marks.Remove(mark);
        }
        if (sendIds)
        {
            _ = CallModuleAsync("removeMarks", _root, removed.Select(mark => mark.Id).ToArray());
        }
    }

    /// <summary>
    /// The characters a mark's color may hold: enough for hexadecimal, functional and named colors and CSS variables, and
    /// none that could end the declaration or the attribute the module writes it into.
    /// </summary>
    [GeneratedRegex(@"^[A-Za-z0-9#(),.%/+\- ]{1,200}$")]
    private static partial Regex CssColor();
}

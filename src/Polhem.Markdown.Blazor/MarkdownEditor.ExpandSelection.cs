using Polhem.Markdown.Editing;

namespace Polhem.Markdown.Blazor;

// Expanding and shrinking the selection along the structure of the text, as Expand Selection and Shrink Selection do
// in code editors, as in the Avalonia editor (polhem-dev/polhem-markdown#238). The keys reach it as commands from the
// page; the selections are kept in the textarea's text.
public partial class MarkdownEditor
{
    /// <summary>The selections that expanding left behind, the latest on top, for shrinking to go back to.</summary>
    private readonly Stack<(int Start, int Length)> _selectionsBeforeExpand = new();

    /// <summary>The selection that expanding or shrinking last made, to tell whether the user has changed it since.</summary>
    private (int Start, int Length)? _expandedSelection;

    /// <summary>
    /// Grows the selection to the next larger part of the text that contains it: the word, the sentence, each block around
    /// it, each section, and the whole text.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A block is a paragraph with all its lines, a list item, a whole list, a block quote, a code block (first its code,
    /// then the block with its fences), a table row or a whole table. A section is a heading with what follows it up to the
    /// next heading of the same or a higher level. A part the same as the selection is passed over, and nothing happens when
    /// the whole text is selected.
    /// </para>
    /// <para>
    /// It starts from the selection as the page last reported it, and scrolls the new selection into view without moving
    /// the focus. The keys are Shift+Alt+Right, and Ctrl+Shift+Cmd+Right on a Mac. It works when the editor is read-only
    /// too.
    /// </para>
    /// </remarks>
    /// <returns>A task that completes when the selection has changed in the page.</returns>
    public Task ExpandSelectionAsync() => SelectScopeAsync(ExpandedSelection);

    /// <summary>
    /// Takes the selection back to what it was before the last <see cref="ExpandSelectionAsync"/>, in the order expanding
    /// went.
    /// </summary>
    /// <remarks>
    /// Nothing happens when the selection has not been expanded, or has changed since in another way, such as by the
    /// mouse or by typing. The keys are Shift+Alt+Left, and Ctrl+Shift+Cmd+Left on a Mac.
    /// </remarks>
    /// <returns>A task that completes when the selection has changed in the page.</returns>
    public Task ShrinkSelectionAsync() => SelectScopeAsync(ShrunkSelection);

    private async Task SelectScopeAsync(Func<int, int, (int Start, int Length)?> scope)
    {
        if (_module is null || scope(_selection.Start, _selection.End - _selection.Start) is not { } next)
        {
            return;
        }
        await CallModuleAsync("select", _root, next.Start, next.Start + next.Length);
        await TakeSelectionAsync([next.Start, next.Start + next.Length]);
    }

    /// <summary>
    /// The selection expanding makes from the one of <paramref name="length"/> characters at <paramref name="start"/> in
    /// the textarea's text, which it records for shrinking, or <see langword="null"/> when there is none.
    /// </summary>
    /// <remarks>Under interactive server rendering the range comes from the browser, so one outside the text is ignored.</remarks>
    private (int Start, int Length)? ExpandedSelection(int start, int length)
    {
        if (!IsInText(start, length))
        {
            return null;
        }
        var current = (start, length);
        if (_expandedSelection != current)
        {
            _selectionsBeforeExpand.Clear();
        }
        if (SelectionScopes.Expand(_text, start, length) is not { } next)
        {
            return null;
        }
        _selectionsBeforeExpand.Push(current);
        _expandedSelection = next;
        return next;
    }

    /// <summary>
    /// The selection shrinking goes back to from the one of <paramref name="length"/> characters at
    /// <paramref name="start"/> in the textarea's text, or <see langword="null"/> when it was not made by expanding.
    /// </summary>
    private (int Start, int Length)? ShrunkSelection(int start, int length)
    {
        if (_expandedSelection != (start, length) || !_selectionsBeforeExpand.TryPop(out var previous))
        {
            return null;
        }
        _expandedSelection = previous;
        return previous;
    }

    /// <summary>
    /// The command's answer to a key that expands or shrinks the selection: an edit that changes no text and only selects,
    /// or <see langword="null"/> when the selection stays.
    /// </summary>
    private static MarkdownEdit? SelectScope(Func<int, int, (int Start, int Length)?> scope, int start, int length) =>
        scope(start, length) is { } next ? new MarkdownEdit(start, 0, "", next.Start, next.Length) : null;

    private bool IsInText(int start, int length) => start >= 0 && length >= 0 && start <= _text.Length - length;
}

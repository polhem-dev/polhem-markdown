using Microsoft.AspNetCore.Components;
using Polhem.Markdown.Editing;

namespace Polhem.Markdown.Blazor;

// The selection, and changes to ranges of the text from code, for a host that works on part of the text.
public partial class MarkdownEditor
{
    /// <summary>The selection as the module last reported it, in the textarea's text.</summary>
    private (int Start, int End) _selection;

    /// <summary>Whether the caret is at the start of the selection, as after the user selected backwards.</summary>
    private bool _caretAtStart;

    /// <summary>
    /// Gets or sets what happens when the caret moves or the selection changes, whether by the user, by an edit, or from
    /// code.
    /// </summary>
    /// <remarks>
    /// <see cref="SelectAsync"/>, <see cref="ReplaceAsync(IEnumerable{MarkdownReplacement})"/> and the preview's methods
    /// raise it once at most, before their tasks complete. The user's changes reach it at most once a frame, a moment after
    /// they happen in the page.
    /// </remarks>
    [Parameter]
    public EventCallback SelectionChanged { get; set; }

    /// <summary>Gets where the selection starts, as an offset in <see cref="Markdown"/>, as last reported by the page.</summary>
    /// <remarks>With nothing selected, it is where the caret is.</remarks>
    public int SelectionStart => ToHostOffset(_selection.Start);

    /// <summary>Gets how many UTF-16 code units the selection covers: 0 when nothing is selected.</summary>
    public int SelectionLength => ToHostOffset(_selection.End) - ToHostOffset(_selection.Start);

    /// <summary>Gets the selected text, or an empty string when nothing is selected.</summary>
    public string SelectedText
    {
        get
        {
            var start = Math.Min(_selection.Start, _text.Length);
            var end = Math.Clamp(_selection.End, start, _text.Length);
            return EditorLineEndings.ToHost(_text[start..end], _crLf);
        }
    }

    /// <summary>
    /// Selects <paramref name="length"/> characters from <paramref name="start"/> and scrolls them into view, without
    /// moving the focus.
    /// </summary>
    /// <remarks>A length of 0 clears the selection and moves the caret to <paramref name="start"/>.</remarks>
    /// <param name="start">Where the selection starts, as an offset in <see cref="Markdown"/>.</param>
    /// <param name="length">How many UTF-16 code units to select.</param>
    /// <returns>A task that completes when the selection has changed in the page.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The range is not within the text.</exception>
    public async Task SelectAsync(int start, int length)
    {
        TextRanges.Check(start, length, HostLength);
        if (_module is null)
        {
            return;
        }
        var from = ToTextareaOffset(start);
        var to = ToTextareaOffset(start + length);
        await CallModuleAsync("select", _root, from, to);
        await TakeSelectionAsync([from, to]);
    }

    /// <summary>
    /// Replaces <paramref name="length"/> characters from <paramref name="start"/> with <paramref name="text"/>, as one
    /// step to undo.
    /// </summary>
    /// <remarks>See <see cref="ReplaceAsync(IEnumerable{MarkdownReplacement})"/>.</remarks>
    /// <param name="start">Where the range starts, as an offset in <see cref="Markdown"/>.</param>
    /// <param name="length">How many UTF-16 code units the range covers: 0 to insert.</param>
    /// <param name="text">The text that takes the range's place: empty to delete.</param>
    /// <returns>Whether the change was made.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The range is not within the text.</exception>
    public Task<bool> ReplaceAsync(int start, int length, string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return ReplaceAsync([new MarkdownReplacement(start, length, text)]);
    }

    /// <summary>
    /// Makes <paramref name="replacements"/> together, as one step to undo, with every offset in the text as it is before
    /// any of them.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The ranges may come in any order but must not overlap: a range may end where the next starts, and an insertion may
    /// sit at the start or the end of a range, but two insertions at the same offset are rejected, because their order
    /// would be a guess. Nothing changes when one is rejected.
    /// </para>
    /// <para>
    /// The offsets are in <see cref="Markdown"/> as the editor last reported it. The user may have typed on in the page
    /// since; the changes move past what they typed, and are not made when they typed inside one of the ranges. The caret
    /// and the selection follow the changes as they do when the user types, and the view does not scroll. It changes the
    /// text when the editor is read-only too, as setting <see cref="Markdown"/> does; unlike that, it keeps the undo
    /// history. <see cref="MarkdownChanged"/> reports the result once.
    /// </para>
    /// </remarks>
    /// <param name="replacements">The changes to make.</param>
    /// <returns>
    /// Whether the changes were made: <see langword="false"/> when the user changed one of the ranges meanwhile, or the
    /// editor is not interactive.
    /// </returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="replacements"/>, one of them, or the text of one is <see langword="null"/>.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">A range is not within the text.</exception>
    /// <exception cref="ArgumentException">Two ranges overlap, or two insertions are at the same offset.</exception>
    public async Task<bool> ReplaceAsync(IEnumerable<MarkdownReplacement> replacements)
    {
        ArgumentNullException.ThrowIfNull(replacements);
        var ordered = TextRanges.Order(replacements, HostLength);
        if (ordered.Count == 0)
        {
            return true;
        }
        return await ReplaceTextareaAsync([.. ordered.Select(replacement => (
            ToTextareaOffset(replacement.Start),
            ToTextareaOffset(replacement.Start + replacement.Length),
            EditorLineEndings.ToTextarea(replacement.Text)))]);
    }

    /// <summary>
    /// Makes <paramref name="changes"/>, ordered and apart, in the textarea's text as it is after edit
    /// <see cref="_version"/>, as one step to undo. Returns whether the page made them.
    /// </summary>
    private async Task<bool> ReplaceTextareaAsync(IReadOnlyList<(int Start, int End, string Text)> changes)
    {
        if (_module is null)
        {
            return false;
        }

        // An array of arrays rather than objects, so trimming cannot remove what serializes them.
        var sent = changes.Select(change => new object[] { change.Start, change.End, change.Text }).ToArray();
        return await TakeSelectionAsync(await InvokeModuleAsync<int[]?>("replace", _root, _version, sent));
    }

    /// <summary>
    /// Takes the selection the module reported, in the textarea's text, with <paramref name="backward"/> set when the
    /// caret is at its start.
    /// </summary>
    /// <remarks>Under interactive server rendering the values come from the browser, so they are kept within the text.</remarks>
    internal async Task OnSelectionChangedAsync(int start, int end, bool backward = false)
    {
        var (selection, caretAtStart) = (_selection, _caretAtStart);
        await TakeSelectionAsync([start, end], backward);
        if (_selection == selection && _caretAtStart != caretAtStart)
        {
            // The same range, with the caret moved to its other end.
            await SelectionChanged.InvokeAsync();
        }
        await OnSelectionMovedForFindAsync();
    }

    /// <summary>
    /// Takes the selection a change left, as the module answered it, and tells the host if it moved.
    /// </summary>
    /// <returns>Whether there was a selection: the module's answer is <see langword="null"/> when it made no change.</returns>
    /// <remarks>A selection made from code has the caret at its end, unless <paramref name="backward"/> says otherwise.</remarks>
    private async Task<bool> TakeSelectionAsync(int[]? selection, bool backward = false)
    {
        if (selection is not [var start, var end])
        {
            return false;
        }
        start = Math.Clamp(start, 0, _text.Length);
        end = Math.Clamp(end, start, _text.Length);
        _caretAtStart = backward && start < end;
        if ((start, end) != _selection)
        {
            _selection = (start, end);
            await SelectionChanged.InvokeAsync();
        }
        return true;
    }

    /// <summary>The length of the host's text: one more for every line break when it uses <c>\r\n</c>.</summary>
    private int HostLength => ToHostOffset(_text.Length);

    /// <summary>The offset in the host's text of <paramref name="offset"/> in the textarea's text.</summary>
    internal int ToHostOffset(int offset) => EditorLineEndings.ToHostOffset(_text, offset, _crLf);

    private int ToTextareaOffset(int hostOffset) => EditorLineEndings.ToTextareaOffset(_text, hostOffset, _crLf);
}

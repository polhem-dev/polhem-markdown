namespace Polhem.Markdown.Blazor;

// The commands of an Edit menu, for a host that offers them in its own menu, toolbar or context menu
// (polhem-dev/polhem-markdown#165), and where the caret is. The keys do the same in the page.
public partial class MarkdownEditor
{
    /// <summary>Gets the position of the caret, as an offset in <see cref="Markdown"/>: one end of the selection.</summary>
    /// <remarks>
    /// It is the end of the selection unless the user selected backwards. <see cref="SetCaretOffsetAsync"/> moves it, and
    /// <see cref="SelectionChanged"/> tells when it moved.
    /// </remarks>
    public int CaretOffset => _caretAtStart ? SelectionStart : SelectionStart + SelectionLength;

    /// <summary>Removes the selection and puts it on the clipboard, as one step to undo.</summary>
    /// <remarks>
    /// With nothing selected it takes the caret's whole line, as its key does. It does nothing when the editor is read-only.
    /// The browser puts text on the clipboard only for a page in a secure context, and may refuse a page that is not in
    /// front; then nothing is removed.
    /// </remarks>
    /// <returns>Whether the text went to the clipboard and was removed.</returns>
    public Task<bool> CutAsync() => CopyOrCutAsync(cut: true);

    /// <summary>Puts the selection on the clipboard.</summary>
    /// <remarks>
    /// With nothing selected it copies the caret's whole line, as its key does. The browser puts text on the clipboard
    /// only for a page in a secure context, and may refuse a page that is not in front.
    /// </remarks>
    /// <returns>Whether the text went to the clipboard.</returns>
    public Task<bool> CopyAsync() => CopyOrCutAsync(cut: false);

    /// <summary>
    /// Pastes the text on the clipboard over the selection, as one step to undo, as the paste key does: an address pasted
    /// over a selection on one line makes the selection a link to it.
    /// </summary>
    /// <remarks>
    /// It does nothing when the editor is read-only. A page reads the clipboard only in a secure context, and the browser
    /// may ask the user first or refuse; the user's own paste key needs neither.
    /// </remarks>
    /// <returns>Whether there was text to paste; the edit reaches <see cref="Markdown"/> from the page.</returns>
    public async Task<bool> PasteAsync() =>
        !IsReadOnly && _module is not null && await InvokeModuleAsync<bool>("paste", _root);

    /// <summary>Selects the whole text.</summary>
    /// <returns>A task that completes when the text is selected.</returns>
    public async Task SelectAllAsync()
    {
        if (_module is not null)
        {
            await TakeSelectionAsync(await InvokeModuleAsync<int[]?>("selectAll", _root));
        }
    }

    private async Task<bool> CopyOrCutAsync(bool cut) =>
        (!cut || !IsReadOnly) && _module is not null && await InvokeModuleAsync<bool>("copy", _root, cut);
}

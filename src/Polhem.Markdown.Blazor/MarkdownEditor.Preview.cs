using Polhem.Markdown.Editing;

namespace Polhem.Markdown.Blazor;

// A replacement shown before it is made, which the host accepts or rejects, leaving only the net change in the undo
// history.
public partial class MarkdownEditor
{
    /// <summary>The latest preview: pending, or undone and waiting for a redo that may bring it back.</summary>
    private MarkdownReplacementPreview? _preview;

    private int _previewIds;

    /// <summary>
    /// Shows a replacement of <paramref name="length"/> characters from <paramref name="start"/> with
    /// <paramref name="text"/> before making it: the range struck through, followed by <paramref name="text"/>, until the
    /// host accepts or rejects it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <paramref name="text"/> is inserted into the text right after the range, so <see cref="Markdown"/> holds it while
    /// the preview is pending; <see cref="GetMarkdownWithoutPreview"/> gives the text without it, for a host that saves
    /// meanwhile. The user cannot edit the inserted text, but can edit anywhere else, the range included.
    /// </para>
    /// <para>
    /// <see cref="MarkdownReplacementPreview.AcceptAsync"/> leaves one step in the undo history, which turns the range
    /// into <paramref name="text"/>, and <see cref="MarkdownReplacementPreview.RejectAsync"/> leaves none. The edits made
    /// elsewhere while the preview is pending keep their own steps. Undoing past the edits made since the preview started
    /// removes it until it is redone.
    /// </para>
    /// <para>
    /// One preview is pending at a time. It changes the text when the editor is read-only too, as
    /// <see cref="ReplaceAsync(int, int, string)"/> does. The <c>--pmd-preview-removed</c> and <c>--pmd-preview-added</c>
    /// CSS variables set its colors.
    /// </para>
    /// </remarks>
    /// <param name="start">Where the range starts, as an offset in <see cref="Markdown"/>.</param>
    /// <param name="length">How many UTF-16 code units the range covers: 0 to insert.</param>
    /// <param name="text">The text that would take the range's place: empty to delete.</param>
    /// <returns>
    /// The preview, which the host accepts or rejects; <see langword="null"/> when the user changed the range meanwhile, or
    /// the editor is not interactive.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The range is not within the text.</exception>
    /// <exception cref="ArgumentException">The range and <paramref name="text"/> are both empty.</exception>
    /// <exception cref="InvalidOperationException">Another preview is pending.</exception>
    public async Task<MarkdownReplacementPreview?> PreviewReplaceAsync(int start, int length, string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        TextRanges.Check(start, length, HostLength);
        if (length == 0 && text.Length == 0)
        {
            throw new ArgumentException("The replacement changes nothing: the range and the text are both empty.", nameof(text));
        }
        if (_preview is { IsPending: true })
        {
            throw new InvalidOperationException("Another preview is pending. Accept or reject it first.");
        }
        if (_module is null)
        {
            return null;
        }

        var proposed = EditorLineEndings.ToTextarea(text);
        var from = ToTextareaOffset(start);
        var to = ToTextareaOffset(start + length);
        var previous = _preview;
        var preview = new MarkdownReplacementPreview(this, ++_previewIds, text, from, to, proposed.Length);

        // NOTE: the preview is the editor's before the module answers, as the module reports where it is first.
        _preview = preview;
        var selection = await InvokeModuleAsync<int[]?>("previewReplace", _root, preview.Id, _version, from, to, proposed);
        if (selection is null)
        {
            if (_preview == preview)
            {
                _preview = previous;
            }
            return null;
        }
        previous?.End();
        await TakeSelectionAsync(selection);
        return preview;
    }

    /// <summary>
    /// Gets <see cref="Markdown"/> without the proposed text of the pending preview: the text as it would be if the preview
    /// were rejected now.
    /// </summary>
    /// <returns>The text without the proposed text, or <see cref="Markdown"/>'s text when no preview is pending.</returns>
    public string GetMarkdownWithoutPreview()
    {
        var text = _text;
        if (_preview is { IsPending: true } preview && preview.TextProposed is { Length: > 0 } proposed
            && proposed.Start + proposed.Length <= text.Length)
        {
            text = text.Remove(proposed.Start, proposed.Length);
        }
        return EditorLineEndings.ToHost(text, _crLf);
    }

    /// <summary>Accepts or rejects <paramref name="preview"/> in the page; see <see cref="MarkdownReplacementPreview"/>.</summary>
    internal async Task<bool> ResolvePreviewAsync(MarkdownReplacementPreview preview, bool accept)
    {
        if (!preview.IsPending || preview != _preview || _module is null)
        {
            return false;
        }
        return await TakeSelectionAsync(await InvokeModuleAsync<int[]?>("resolvePreview", _root, preview.Id, accept));
    }

    /// <summary>Takes where the preview is and its state from the module, in the textarea's text.</summary>
    /// <remarks>Under interactive server rendering the values come from the browser; a state it does not know is dropped.</remarks>
    internal void OnPreviewChanged(int id, int state, int originalStart, int originalLength, int proposedLength)
    {
        if (_preview is not { } preview || preview.Id != id
            || !Enum.IsDefined((MarkdownReplacementPreview.PreviewState)state))
        {
            return;
        }
        var length = _text.Length;
        originalStart = Math.Clamp(originalStart, 0, length);
        originalLength = Math.Clamp(originalLength, 0, length - originalStart);
        proposedLength = Math.Clamp(proposedLength, 0, length - originalStart - originalLength);
        preview.Update((MarkdownReplacementPreview.PreviewState)state, originalStart, originalLength, proposedLength);
        if (preview.IsEnded)
        {
            _preview = null;
        }
    }

    /// <summary>Ends the latest preview for good, when the host sets another text.</summary>
    private void EndPreview()
    {
        var preview = _preview;
        _preview = null;
        preview?.End();
    }
}

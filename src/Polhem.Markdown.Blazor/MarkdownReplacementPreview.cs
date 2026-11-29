namespace Polhem.Markdown.Blazor;

/// <summary>
/// A replacement shown in <see cref="MarkdownEditor"/> before it is made, made by
/// <see cref="MarkdownEditor.PreviewReplaceAsync"/>: the original range struck through, followed by the proposed text,
/// until the host accepts or rejects it.
/// </summary>
/// <remarks>
/// <para>
/// Accepting leaves one step in the undo history, which turns the original range into the proposed text; rejecting leaves
/// none. Edits made elsewhere while the preview is pending keep their own steps either way.
/// </para>
/// <para>
/// The proposed text cannot be edited while the preview is pending. The original range can, and accepting replaces what it
/// holds then.
/// </para>
/// </remarks>
public sealed class MarkdownReplacementPreview
{
    private readonly MarkdownEditor _editor;
    private int _originalStart;
    private int _proposedStart;
    private int _proposedLength;
    private PreviewState _state = PreviewState.Pending;

    /// <summary>Where the preview was in the host's text when it stopped being pending.</summary>
    private (int Start, int Length, int ProposedStart) _kept;

    internal MarkdownReplacementPreview(MarkdownEditor editor, int id, string text, int start, int end, int proposedLength)
    {
        _editor = editor;
        Id = id;
        Text = text;
        _originalStart = start;
        _proposedStart = end;
        _proposedLength = proposedLength;
    }

    /// <summary>
    /// Occurs when <see cref="IsPending"/> changes: when the preview is accepted or rejected, ends for another reason, or
    /// comes back because the user redid the step that undid it.
    /// </summary>
    /// <remarks>It does not render the host; a handler that changes what the host shows calls <c>StateHasChanged</c>.</remarks>
    public event EventHandler? PendingChanged;

    /// <summary>Gets the proposed text.</summary>
    public string Text { get; }

    /// <summary>Gets where the original range starts now, as an offset in <see cref="MarkdownEditor.Markdown"/>.</summary>
    /// <remarks>Once the preview is no longer pending, it keeps where the range was then.</remarks>
    public int Start => IsPending ? _editor.ToHostOffset(_originalStart) : _kept.Start;

    /// <summary>Gets how many UTF-16 code units the original range covers now.</summary>
    /// <remarks>Once the preview is no longer pending, it keeps how long the range was then.</remarks>
    public int Length => IsPending ? ProposedStart - Start : _kept.Length;

    /// <summary>
    /// Gets where the proposed text starts now, as an offset in <see cref="MarkdownEditor.Markdown"/>: right after the
    /// original range.
    /// </summary>
    public int ProposedStart => IsPending ? _editor.ToHostOffset(_proposedStart) : _kept.ProposedStart;

    /// <summary>Gets whether the preview is shown and waits to be accepted or rejected.</summary>
    /// <remarks>
    /// <para>
    /// It becomes <see langword="false"/> for good when the preview is accepted or rejected, when
    /// <see cref="MarkdownEditor.Markdown"/> is set, when a change from code alters the proposed text, which leaves that
    /// text in place as an ordinary edit, or when another preview starts.
    /// </para>
    /// <para>
    /// Undoing the step that showed the preview makes it <see langword="false"/> too, and redoing that step makes it
    /// <see langword="true"/> again, until an edit clears what there is to redo.
    /// </para>
    /// </remarks>
    public bool IsPending => _state == PreviewState.Pending;

    /// <summary>The number the script module knows the preview by.</summary>
    internal int Id { get; }

    /// <summary>Whether the preview is over and cannot come back.</summary>
    internal bool IsEnded => _state == PreviewState.Ended;

    /// <summary>Where the proposed text is in the textarea's text.</summary>
    internal (int Start, int Length) TextProposed => (_proposedStart, _proposedLength);

    /// <summary>Makes the replacement: the original range becomes the proposed text, as one step to undo.</summary>
    /// <returns>
    /// Whether the preview was pending and has been accepted; if not, nothing changes. It is also
    /// <see langword="false"/> when the page could not be reached.
    /// </returns>
    public Task<bool> AcceptAsync() => _editor.ResolvePreviewAsync(this, accept: true);

    /// <summary>Removes the proposed text, leaving nothing in the undo history.</summary>
    /// <returns>
    /// Whether the preview was pending and has been rejected; if not, nothing changes. It is also
    /// <see langword="false"/> when the page could not be reached.
    /// </returns>
    public Task<bool> RejectAsync() => _editor.ResolvePreviewAsync(this, accept: false);

    /// <summary>
    /// Takes where the preview is and what state it is in from the script module, in the textarea's text, and tells the
    /// host when it stopped or started being pending.
    /// </summary>
    internal void Update(PreviewState state, int originalStart, int originalLength, int proposedLength)
    {
        if (IsEnded)
        {
            return;
        }
        var wasPending = IsPending;
        if (wasPending)
        {
            _kept = (Start, Length, ProposedStart);
        }
        if (state != PreviewState.Ended)
        {
            _originalStart = originalStart;
            _proposedStart = originalStart + originalLength;
            _proposedLength = proposedLength;
        }
        _state = state;
        if (wasPending != IsPending)
        {
            PendingChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Ends the preview for good, as setting another text does.</summary>
    internal void End() => Update(PreviewState.Ended, 0, 0, 0);

    /// <summary>The states the script module reports a preview in, by these numbers.</summary>
    internal enum PreviewState
    {
        Pending = 0,
        Undone = 1,
        Ended = 2,
    }
}

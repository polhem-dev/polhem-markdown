namespace Polhem.Markdown.Blazor;

// Find and replace in the source (polhem-dev/polhem-markdown#164), with the Avalonia editor's TextFinder so both editors
// find the same matches: the matches, their highlights, and replacing them. The matches are found here, in the text as
// the textarea holds it, and the module draws them and moves them with the edits until they are found again.
public partial class MarkdownEditor
{
    private readonly List<(int Start, int End)> _findMatches = [];
    private TextFinder? _finder;
    private string? _findQuery;
    private MarkdownFindOptions _findOptions;
    private int _findCurrent = -1;

    /// <summary>The version of the text the matches were found in.</summary>
    private int _foundVersion = -1;

    /// <summary>
    /// Where the next match is looked for once the edit of <see cref="ReplaceCurrentMatchAsync"/> arrives, or
    /// <see langword="null"/> when no replacement is on its way.
    /// </summary>
    private int? _findAfterReplace;

    /// <summary>Gets the number of matches of the current find, or 0.</summary>
    public int FindMatchCount => _findMatches.Count;

    /// <summary>
    /// Gets the position of the current match among the matches, from 1, or 0 when there is none, as after an edit that
    /// moved the selection off the match.
    /// </summary>
    public int CurrentFindMatch => _findCurrent + 1;

    /// <summary>
    /// Finds <paramref name="text"/> in the source, highlights every match, and selects the first one at or after the
    /// selection, or the first one in the text, scrolling it into view. The highlights follow the edits until
    /// <see cref="CloseFindAsync"/>. When the find bar is open, it shows the text and the options.
    /// </summary>
    /// <remarks>
    /// The matches are found in the text with <c>\n</c> line breaks, whatever breaks <see cref="Markdown"/> uses, so a
    /// regular expression matches a line break with <c>\n</c>. <c>--pmd-find</c> and <c>--pmd-find-current</c> set the
    /// colors of the matches.
    /// </remarks>
    /// <param name="text">The text to find. An empty text finds nothing.</param>
    /// <param name="options">How to find it.</param>
    /// <returns>The number of matches.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="options"/> has <see cref="MarkdownFindOptions.RegularExpression"/> and <paramref name="text"/> is
    /// not a valid regular expression.
    /// </exception>
    public async Task<int> FindAsync(string text, MarkdownFindOptions options = MarkdownFindOptions.None)
    {
        ArgumentNullException.ThrowIfNull(text);
        var finder = new TextFinder(text, options);
        if (_findOpen)
        {
            SetBarQuery(text, options);
            _findInvalid = false;
        }
        await RunFindAsync(finder, text, options);
        return _findMatches.Count;
    }

    /// <summary>Selects the next match, after the last one the first. Returns whether there is a match.</summary>
    /// <remarks>With no match current, as after an edit, it is the first match after the selection.</remarks>
    /// <returns>Whether there is a match.</returns>
    public Task<bool> FindNextAsync() => StepAsync(1);

    /// <summary>Selects the previous match, before the first one the last. Returns whether there is a match.</summary>
    /// <remarks>With no match current, as after an edit, it is the last match before the selection.</remarks>
    /// <returns>Whether there is a match.</returns>
    public Task<bool> FindPreviousAsync() => StepAsync(-1);

    /// <summary>
    /// Replaces the current match with <paramref name="replacement"/>, as one step to undo, and selects the next match
    /// once the edit has reached the component.
    /// </summary>
    /// <remarks>
    /// With no match current, it selects the next match instead and replaces nothing, so the user sees what the next press
    /// replaces. Nothing changes when the editor is read-only. With <see cref="MarkdownFindOptions.RegularExpression"/>,
    /// <c>$1</c> or <c>${name}</c> in <paramref name="replacement"/> is the text of that group of the match.
    /// </remarks>
    /// <param name="replacement">The text that takes the match's place: empty to delete it.</param>
    /// <returns>Whether a match was replaced.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="replacement"/> is <see langword="null"/>.</exception>
    public async Task<bool> ReplaceCurrentMatchAsync(string replacement)
    {
        ArgumentNullException.ThrowIfNull(replacement);
        if (!await CanReplaceMatchesAsync())
        {
            return false;
        }
        if (_findCurrent < 0)
        {
            await StepAsync(1);
            return false;
        }
        var (start, end) = _findMatches[_findCurrent];
        var text = EditorLineEndings.ToTextarea(_finder!.Replacement(_text, (start, end - start), replacement));
        _findAfterReplace = start + text.Length;
        if (await ReplaceTextareaAsync([(start, end, text)]))
        {
            return true;
        }
        _findAfterReplace = null;
        return false;
    }

    /// <summary>Replaces every match with <paramref name="replacement"/>, as one step to undo.</summary>
    /// <remarks>
    /// Nothing changes when the editor is read-only. With <see cref="MarkdownFindOptions.RegularExpression"/>, <c>$1</c>
    /// or <c>${name}</c> in <paramref name="replacement"/> is the text of that group of each match.
    /// </remarks>
    /// <param name="replacement">The text that takes each match's place: empty to delete them.</param>
    /// <returns>The number of matches replaced.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="replacement"/> is <see langword="null"/>.</exception>
    public async Task<int> ReplaceAllMatchesAsync(string replacement)
    {
        ArgumentNullException.ThrowIfNull(replacement);
        if (!await CanReplaceMatchesAsync())
        {
            return 0;
        }
        var finder = _finder!;
        var source = _text;
        var changes = _findMatches
            .Select(match => (match.Start, match.End,
                EditorLineEndings.ToTextarea(finder.Replacement(source, (match.Start, match.End - match.Start), replacement))))
            .ToList();
        return await ReplaceTextareaAsync(changes) ? changes.Count : 0;
    }

    /// <summary>
    /// Whether there are matches to replace, found in the text as it is now: an edit since they were found is taken in
    /// first, as the scan that would find them again may not have run yet.
    /// </summary>
    private async Task<bool> CanReplaceMatchesAsync()
    {
        if (IsReadOnly || _finder is null || _module is null)
        {
            return false;
        }
        if (_foundVersion != _version)
        {
            await KeepFindAsync();
        }
        return _findMatches.Count > 0;
    }

    private async Task RunFindAsync(TextFinder finder, string text, MarkdownFindOptions options)
    {
        _finder = finder;
        _findQuery = text;
        _findOptions = options;
        _findAfterReplace = null;
        Collect();
        if (_findMatches.Count == 0)
        {
            _findCurrent = -1;
        }
        else
        {
            var selectionStart = _selection.Start;
            var first = _findMatches.FindIndex(match => match.Start >= selectionStart);
            _findCurrent = first >= 0 ? first : 0;
        }
        await ShowMatchesAsync(select: true);
    }

    private void Collect()
    {
        _findMatches.Clear();
        if (_finder is not null)
        {
            _findMatches.AddRange(_finder.FindAll(_text).Select(match => (match.Start, match.Start + match.Length)));
        }
        _foundVersion = _version;
    }

    private async Task<bool> StepAsync(int direction)
    {
        if (_finder is not null && _foundVersion != _version)
        {
            await KeepFindAsync();
        }
        if (_findMatches.Count == 0)
        {
            return false;
        }
        if (_findCurrent >= 0)
        {
            _findCurrent = (_findCurrent + direction + _findMatches.Count) % _findMatches.Count;
        }
        else if (direction > 0)
        {
            var caret = _selection.End;
            var next = _findMatches.FindIndex(match => match.Start >= caret);
            _findCurrent = next >= 0 ? next : 0;
        }
        else
        {
            var caret = _selection.Start;
            var previous = _findMatches.FindLastIndex(match => match.Start < caret);
            _findCurrent = previous >= 0 ? previous : _findMatches.Count - 1;
        }
        await ShowMatchesAsync(select: true);
        return true;
    }

    /// <summary>
    /// Finds again after the text changed, by the user, from code or by the host. After a replacement of the current
    /// match the next match is selected; otherwise the match the selection is on stays current, and with the selection
    /// elsewhere no match is.
    /// </summary>
    private async Task KeepFindAsync()
    {
        if (_finder is null)
        {
            return;
        }
        Collect();
        if (_findAfterReplace is { } after)
        {
            _findAfterReplace = null;
            var next = _findMatches.FindIndex(match => match.Start >= after);
            _findCurrent = _findMatches.Count == 0 ? -1 : Math.Max(next, 0);
            await ShowMatchesAsync(select: true);
            return;
        }
        _findCurrent = _findMatches.IndexOf(_selection);
        await ShowMatchesAsync(select: false);
    }

    /// <summary>
    /// Once the user moves the selection off the current match, no match is current, so the next one is found from
    /// where the selection is.
    /// </summary>
    private async Task OnSelectionMovedForFindAsync()
    {
        if (_findCurrent >= 0 && _foundVersion == _version && _findMatches[_findCurrent] != _selection)
        {
            _findCurrent = -1;
            await ShowMatchesAsync(select: false);
        }
    }

    /// <summary>Sends the matches to the page and shows their count; with <paramref name="select"/>, selects the current one.</summary>
    private async Task ShowMatchesAsync(bool select)
    {
        if (_findOpen)
        {
            await InvokeAsync(StateHasChanged);
        }
        var flat = new int[_findMatches.Count * 2];
        for (var index = 0; index < _findMatches.Count; index++)
        {
            (flat[2 * index], flat[(2 * index) + 1]) = _findMatches[index];
        }
        var selection = await InvokeModuleAsync<int[]?>("showFind", _root, _foundVersion, flat, _findCurrent, select);
        if (select)
        {
            await TakeSelectionAsync(selection);
        }
    }

    /// <summary>Forgets the find, which <see cref="CloseFindAsync"/> ends.</summary>
    private void ClearFind()
    {
        _finder = null;
        _findQuery = null;
        _findAfterReplace = null;
        _findMatches.Clear();
        _findCurrent = -1;
    }
}

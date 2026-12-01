using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Polhem.Markdown.Blazor;

// The find bar of the editor (polhem-dev/polhem-markdown#164), as the Avalonia editor's: a text box, the number of
// matches, buttons for case, whole words and regular expressions, the previous and the next match and closing, and a row
// to replace. Blazor renders it over the top right of the text; the script module handles its keys and the editor's
// own, and moves it to the bottom right while the current match would be under it.
public partial class MarkdownEditor
{
    // The icons are drawn on the same 16 by 16 grid as the Avalonia editor's find bar.
    private const string UpIconPath = "M4 10 8 6 12 10";
    private const string DownIconPath = "M4 6 8 10 12 6";
    private const string CloseIconPath = "M4.5 4.5 11.5 11.5M11.5 4.5 4.5 11.5";
    private const string ReplaceIconPath = "M2.5 8H9.5M7 5.5 9.5 8 7 10.5M12.5 4V12";
    private const string ReplaceAllIconPath = "M2.5 5.5H8.5M6.5 3.5 8.5 5.5 6.5 7.5M2.5 10.5H8.5M6.5 8.5 8.5 10.5 6.5 12.5M12.5 3V13";

    private bool _findOpen;
    private bool _replaceOpen;
    private string _findField = "";
    private string _replaceField = "";
    private bool _findMatchCase;
    private bool _findWholeWord;
    private bool _findRegularExpression;
    private bool _findInvalid;

    /// <summary>Whether the module last heard that the editor takes the keys of find.</summary>
    private bool _findKeys = true;

    /// <summary>The text box the focus moves to once the bar has rendered: the replacement's, the find's, or none.</summary>
    private bool? _focusReplace;

    /// <summary>
    /// Gets or sets the labels of the find bar: the placeholders of its text boxes and the accessible names and tooltips
    /// of its buttons. A <see langword="null"/> label keeps the English one.
    /// </summary>
    [Parameter]
    public Func<MarkdownFindBarItem, string?>? FindBarLabels { get; set; }

    /// <summary>
    /// Gets or sets whether the editor opens find and replace on their keys itself. The default is <see langword="true"/>.
    /// </summary>
    /// <remarks>
    /// The keys are the command shortcut with F for find (Ctrl+F, or Cmd+F on macOS), Ctrl+H for replace (Option+Cmd+F
    /// on macOS), and F3 and Shift+F3 for the next and the previous match, in place of the browser's own find. Set it to
    /// <see langword="false"/> to leave these keys to the browser, or when the host's own key bindings take them and call
    /// <see cref="OpenFindAsync"/> and <see cref="OpenReplaceAsync"/>. Enter, Shift+Enter and Escape in the find bar
    /// work either way.
    /// </remarks>
    [Parameter]
    public bool HandleFindShortcuts { get; set; } = true;

    /// <summary>Gets whether the find bar is open.</summary>
    public bool IsFindOpen => _findOpen;

    /// <summary>Gets whether the find bar is open with its row to replace.</summary>
    public bool IsReplaceOpen => _findOpen && _replaceOpen;

    /// <summary>
    /// Opens the find bar at the top right of the text and moves the focus to it, as the command shortcut with F does:
    /// for a host that offers find from its own menu or button. <paramref name="text"/> is put in the text box and found;
    /// without it, the text box keeps what it had, selected.
    /// </summary>
    /// <remarks>
    /// When the current match is under the bar and scrolling cannot uncover it, as on the first lines of the text, the
    /// bar moves to the bottom right of the text, and stays there until a match is under it there or it closes.
    /// </remarks>
    /// <param name="text">The text to find, or <see langword="null"/> to keep the text box's.</param>
    /// <returns>A task that completes when the bar is open; the focus moves once it has rendered.</returns>
    public Task OpenFindAsync(string? text = null) => OpenBarAsync(text, replace: false);

    /// <summary>
    /// Opens the find bar with its row to replace, as Ctrl+H (Option+Cmd+F on macOS) does. A read-only editor opens find
    /// only.
    /// </summary>
    /// <remarks>
    /// The focus goes to the replace text box when there is a text to find, and to the find text box otherwise.
    /// </remarks>
    /// <param name="text">The text to find, or <see langword="null"/> to keep the text box's.</param>
    /// <returns>A task that completes when the bar is open; the focus moves once it has rendered.</returns>
    public Task OpenReplaceAsync(string? text = null) => OpenBarAsync(text, replace: !IsReadOnly);

    /// <summary>
    /// Closes the find bar and takes the highlights of a find away; the selection stays on the match that was current.
    /// It also ends a find made from code with the bar closed.
    /// </summary>
    /// <remarks>The focus goes back to the text when it was in the bar.</remarks>
    /// <returns>A task that completes when the request has reached the page.</returns>
    public async Task CloseFindAsync()
    {
        ClearFind();
        await CallModuleAsync("endFind", _root);
        if (_findOpen)
        {
            _findOpen = false;
            _replaceOpen = false;
            _focusReplace = null;
            StateHasChanged();
        }
    }

    /// <summary>
    /// Carries out a key of find the module caught, in the text or in the bar: <c>open</c> and <c>openReplace</c> with
    /// the selection, on one line, as the text to find, <c>next</c>, <c>previous</c>, <c>close</c>, <c>replace</c> and
    /// <c>replaceAll</c>.
    /// </summary>
    /// <remarks>Under interactive server rendering the values come from the browser; an unknown action does nothing.</remarks>
    internal Task OnFindKeyAsync(string action, string? selection) => action switch
    {
        "open" => OpenFindAsync(SelectionAsQuery(selection)),
        "openReplace" => OpenReplaceAsync(SelectionAsQuery(selection)),
        "next" => StepAsync(1),
        "previous" => StepAsync(-1),
        "close" => CloseFindAsync(),
        "replace" => ReplaceFromBarAsync(all: false),
        "replaceAll" => ReplaceFromBarAsync(all: true),
        _ => Task.CompletedTask,
    };

    /// <summary>
    /// The selection as a text to find, written as a regular expression when the bar finds those, or
    /// <see langword="null"/> when nothing or more than one line is selected.
    /// </summary>
    private string? SelectionAsQuery(string? selected)
    {
        if (string.IsNullOrEmpty(selected) || selected.Contains('\n', StringComparison.Ordinal))
        {
            return null;
        }
        return _findRegularExpression ? Regex.Escape(selected) : selected;
    }

    private async Task OpenBarAsync(string? text, bool replace)
    {
        _findOpen = true;
        _replaceOpen = replace;
        if (text is not null)
        {
            _findField = text;
            await FindFromBarAsync();
        }
        else if (_findQuery is not null)
        {
            // A find made from code before the bar opened: the bar shows it.
            SetBarQuery(_findQuery, _findOptions);
        }
        else if (_findField.Length > 0)
        {
            // Opened again after it closed: the text box still has the last find, so its matches show again.
            await FindFromBarAsync();
        }
        _focusReplace = replace && _findField.Length > 0;
        StateHasChanged();
    }

    private void SetBarQuery(string text, MarkdownFindOptions options)
    {
        _findField = text;
        _findMatchCase = options.HasFlag(MarkdownFindOptions.MatchCase);
        _findWholeWord = options.HasFlag(MarkdownFindOptions.WholeWord);
        _findRegularExpression = options.HasFlag(MarkdownFindOptions.RegularExpression);
    }

    private MarkdownFindOptions BarOptions =>
        (_findMatchCase ? MarkdownFindOptions.MatchCase : MarkdownFindOptions.None)
        | (_findWholeWord ? MarkdownFindOptions.WholeWord : MarkdownFindOptions.None)
        | (_findRegularExpression ? MarkdownFindOptions.RegularExpression : MarkdownFindOptions.None);

    private async Task FindFromBarAsync()
    {
        TextFinder finder;
        try
        {
            finder = new TextFinder(_findField, BarOptions);
        }
        catch (ArgumentException)
        {
            // A regular expression half typed is not valid yet: the bar says so, and nothing is highlighted.
            _findInvalid = true;
            ClearFind();
            _findQuery = _findField;
            _findOptions = BarOptions;
            await ShowMatchesAsync(select: false);
            return;
        }
        _findInvalid = false;
        await RunFindAsync(finder, _findField, BarOptions);
    }

    private async Task ReplaceFromBarAsync(bool all)
    {
        if (!IsReplaceOpen)
        {
            return;
        }
        if (all)
        {
            await ReplaceAllMatchesAsync(_replaceField);
        }
        else
        {
            await ReplaceCurrentMatchAsync(_replaceField);
        }
    }

    private Task OnFindFieldInputAsync(ChangeEventArgs e)
    {
        _findField = e.Value as string ?? "";
        return FindFromBarAsync();
    }

    private Task ToggleOptionAsync(MarkdownFindBarItem option)
    {
        switch (option)
        {
            case MarkdownFindBarItem.MatchCase:
                _findMatchCase = !_findMatchCase;
                break;
            case MarkdownFindBarItem.WholeWord:
                _findWholeWord = !_findWholeWord;
                break;
            default:
                _findRegularExpression = !_findRegularExpression;
                break;
        }
        return FindFromBarAsync();
    }

    /// <summary>Tells the module whether the editor takes the keys of find, when that changed, and focuses the bar.</summary>
    private async Task RefreshFindAsync()
    {
        if (_module is null)
        {
            return;
        }
        if (HandleFindShortcuts != _findKeys)
        {
            _findKeys = HandleFindShortcuts;
            await CallModuleAsync("findKeys", _root, _findKeys);
        }
        if (_focusReplace is { } replace && _findOpen)
        {
            _focusReplace = null;
            await CallModuleAsync("focusFind", _root, replace);
        }
    }

    private string FindBarLabel(MarkdownFindBarItem item) => FindBarLabels?.Invoke(item) ?? item switch
    {
        MarkdownFindBarItem.Field => "Find",
        MarkdownFindBarItem.MatchCase => "Match case",
        MarkdownFindBarItem.Previous => "Previous match",
        MarkdownFindBarItem.Next => "Next match",
        MarkdownFindBarItem.WholeWord => "Match whole word",
        MarkdownFindBarItem.RegularExpression => "Use regular expression",
        MarkdownFindBarItem.ReplaceField => "Replace",
        MarkdownFindBarItem.Replace => "Replace",
        MarkdownFindBarItem.ReplaceAll => "Replace all",
        _ => "Close",
    };

    /// <summary>The current match and the number of matches: "3/12", or "0/0" when there are none.</summary>
    internal string FindCountText => _findMatches.Count == 0 ? "0/0" : CurrentFindMatch + "/" + _findMatches.Count;

    private void BuildFindBar(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, "div");
        builder.AddAttribute(1, "class", "pmd-editor-find");
        builder.AddAttribute(2, "role", "search");

        builder.OpenElement(3, "div");
        builder.AddAttribute(4, "class", "pmd-editor-find-row");
        BuildFindField(builder, 5, "pmd-editor-find-field", MarkdownFindBarItem.Field, _findField, _findInvalid,
            EventCallback.Factory.Create<ChangeEventArgs>(this, OnFindFieldInputAsync));

        builder.OpenElement(6, "span");
        builder.AddAttribute(7, "class", "pmd-editor-find-count");
        builder.AddAttribute(8, "role", "status");
        builder.AddContent(9, FindCountText);
        builder.CloseElement();

        BuildFindOption(builder, 10, MarkdownFindBarItem.MatchCase, "Aa", _findMatchCase);
        BuildFindOption(builder, 11, MarkdownFindBarItem.WholeWord, "ab", _findWholeWord);
        BuildFindOption(builder, 12, MarkdownFindBarItem.RegularExpression, ".*", _findRegularExpression);
        BuildFindButton(builder, 13, MarkdownFindBarItem.Previous, UpIconPath, () => StepAsync(-1));
        BuildFindButton(builder, 14, MarkdownFindBarItem.Next, DownIconPath, () => StepAsync(1));
        BuildFindButton(builder, 15, MarkdownFindBarItem.Close, CloseIconPath, CloseFindAsync);
        builder.CloseElement();

        if (_replaceOpen)
        {
            builder.OpenElement(16, "div");
            builder.AddAttribute(17, "class", "pmd-editor-find-row");
            BuildFindField(builder, 18, "pmd-editor-find-replace", MarkdownFindBarItem.ReplaceField, _replaceField, invalid: false,
                EventCallback.Factory.Create<ChangeEventArgs>(this, e => _replaceField = e.Value as string ?? ""));
            BuildFindButton(builder, 19, MarkdownFindBarItem.Replace, ReplaceIconPath, () => ReplaceFromBarAsync(all: false));
            BuildFindButton(builder, 20, MarkdownFindBarItem.ReplaceAll, ReplaceAllIconPath, () => ReplaceFromBarAsync(all: true));
            builder.CloseElement();
        }

        builder.CloseElement();
    }

    private void BuildFindField(RenderTreeBuilder builder, int sequence, string className, MarkdownFindBarItem item,
        string value, bool invalid, EventCallback<ChangeEventArgs> onInput)
    {
        var label = FindBarLabel(item);
        builder.OpenRegion(sequence);
        builder.OpenElement(0, "input");
        builder.AddAttribute(1, "type", "text");
        builder.AddAttribute(2, "class", invalid ? className + " pmd-editor-find-invalid" : className);
        builder.AddAttribute(3, "placeholder", label);
        builder.AddAttribute(4, "aria-label", label);
        builder.AddAttribute(5, "aria-invalid", invalid ? "true" : null);
        builder.AddAttribute(6, "spellcheck", "false");
        builder.AddAttribute(7, "value", value);
        builder.AddAttribute(8, "oninput", onInput);
        builder.CloseElement();
        builder.CloseRegion();
    }

    private void BuildFindOption(RenderTreeBuilder builder, int sequence, MarkdownFindBarItem item, string text, bool on)
    {
        var label = FindBarLabel(item);
        builder.OpenRegion(sequence);
        builder.OpenElement(0, "button");
        builder.AddAttribute(1, "type", "button");
        builder.AddAttribute(2, "class", item == MarkdownFindBarItem.WholeWord
            ? "pmd-editor-find-option pmd-editor-find-word"
            : "pmd-editor-find-option");
        builder.AddAttribute(3, "aria-pressed", on ? "true" : "false");
        builder.AddAttribute(4, "aria-label", label);
        builder.AddAttribute(5, "title", label);
        builder.AddAttribute(6, "onclick", EventCallback.Factory.Create(this, () => ToggleOptionAsync(item)));
        builder.AddContent(7, text);
        builder.CloseElement();
        builder.CloseRegion();
    }

    private void BuildFindButton(RenderTreeBuilder builder, int sequence, MarkdownFindBarItem item, string icon, Func<Task> onClick)
    {
        var label = FindBarLabel(item);
        builder.OpenRegion(sequence);
        builder.OpenElement(0, "button");
        builder.AddAttribute(1, "type", "button");
        builder.AddAttribute(2, "class", "pmd-editor-find-button");
        builder.AddAttribute(3, "aria-label", label);
        builder.AddAttribute(4, "title", label);
        builder.AddAttribute(5, "onclick", EventCallback.Factory.Create(this, onClick));
        builder.OpenElement(6, "svg");
        builder.AddAttribute(7, "viewBox", "0 0 16 16");
        builder.AddAttribute(8, "width", "16");
        builder.AddAttribute(9, "height", "16");
        builder.AddAttribute(10, "aria-hidden", "true");
        builder.OpenElement(11, "path");
        builder.AddAttribute(12, "d", icon);
        builder.CloseElement();
        builder.CloseElement();
        builder.CloseElement();
        builder.CloseRegion();
    }
}

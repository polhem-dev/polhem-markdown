using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Polhem.Markdown.Model;

namespace Polhem.Markdown.Blazor;

// A table too wide for the text opens over the page (polhem-dev/polhem-markdown#157).
public partial class MarkdownViewer
{
    private TableNode? _expandedTable;
    private ElementReference _tableDialog;
    private bool _tableViewPending;
    private bool _tablesWatched;

    /// <summary>
    /// Gets or sets whether a table wider than the viewer, which scrolls sideways, shows a button at the top right
    /// corner of the part of it in view that opens the whole table over the page. On by default; a table that fits
    /// shows no button.
    /// </summary>
    /// <remarks>
    /// Whether a table fits is measured in the browser, so the package's script module loads once the text has a table,
    /// and a viewer rendered statically shows no button.
    /// </remarks>
    [Parameter]
    public bool ExpandTables { get; set; } = true;

    /// <summary>
    /// Gets or sets the accessible name and tooltip of the button that opens a table over the page. Set it to translate
    /// the label.
    /// </summary>
    [Parameter]
    public string ExpandTableLabel { get; set; } = "Expand table";

    /// <summary>The table open over the page, for tests.</summary>
    internal TableNode? ExpandedTable => _expandedTable;

    internal void SetTableDialog(ElementReference element) => _tableDialog = element;

    internal void ExpandTable(TableNode table)
    {
        if (_expandedTable is not null)
        {
            return;
        }
        _expandedTable = table;
        _tableViewPending = true;
        StateHasChanged();
    }

    /// <summary>
    /// Has the script mark the tables that do not fit while <see cref="ExpandTables"/> is on and the text has a table, and
    /// stop when it is turned off.
    /// </summary>
    private async Task WatchTablesAsync()
    {
        // NOTE: Blazor calls this only once the component is interactive, never while it renders statically or prerenders,
        // so it needs no check of its own.
        var watch = ExpandTables
            && (_tablesWatched || _document.Blocks.SelectMany(NodeTree.SelfAndDescendants).Any(node => node is TableNode));
        if (watch == _tablesWatched)
        {
            return;
        }
        if (!watch && _module is null)
        {
            _tablesWatched = false;
            return;
        }
        try
        {
            _module ??= JS.InvokeAsync<IJSObjectReference>("import", ModulePath).AsTask();
            var module = await _module;
            await module.InvokeVoidAsync(watch ? "watchTables" : "unwatchTables", _root);
            _tablesWatched = watch;
        }
        catch (JSException)
        {
            ForgetFailedImport();
        }
        catch (JSDisconnectedException)
        {
            // The circuit is gone.
        }
        catch (TaskCanceledException)
        {
            ForgetFailedImport();
        }
    }

    /// <summary>Has the script open the dialog the last render wrote.</summary>
    private async Task OpenTableViewAsync()
    {
        _tableViewPending = false;
        try
        {
            _module ??= JS.InvokeAsync<IJSObjectReference>("import", ModulePath).AsTask();
            var module = await _module;
            _bridge ??= DotNetObjectReference.Create(new MarkdownViewerBridge(this));
            await module.InvokeVoidAsync("openTableView", _tableDialog, _bridge);
            return;
        }
        catch (JSException)
        {
            ForgetFailedImport();
        }
        catch (JSDisconnectedException)
        {
            // The circuit is gone.
            return;
        }
        catch (TaskCanceledException)
        {
            ForgetFailedImport();
        }

        // Without the script the dialog cannot open, so it is not left in the page.
        OnTableViewClosed();
    }

    /// <summary>
    /// Closes the table open over the page, if any, before a link in it moves to an anchor in the text, which the dialog
    /// would hide.
    /// </summary>
    private async Task CloseTableViewAsync()
    {
        if (_expandedTable is null || _module is not { IsCompletedSuccessfully: true } module)
        {
            return;
        }
        try
        {
            await (await module).InvokeVoidAsync("closeDialog", _tableDialog);
        }
        catch (JSException)
        {
            // The dialog already left the page.
        }
        catch (TaskCanceledException)
        {
            // The page did not answer in time.
        }
        OnTableViewClosed();
    }

    /// <summary>Takes the dialog out of the page once the script reports it closed.</summary>
    internal void OnTableViewClosed()
    {
        if (_expandedTable is null)
        {
            return;
        }
        _expandedTable = null;
        _tableViewPending = false;
        StateHasChanged();
    }
}

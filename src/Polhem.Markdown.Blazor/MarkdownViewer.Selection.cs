using Microsoft.JSInterop;

namespace Polhem.Markdown.Blazor;

// Copying the viewer's text as the Avalonia viewer copies it, and the commands of an Edit menu for a host that offers
// them in its own controls (polhem-dev/polhem-markdown#171). The browser selects; the script module builds the text.
public partial class MarkdownViewer
{
    private bool _copyWatched;

    /// <summary>Whether the module takes the copies made from the viewer, which the first press in it asks for.</summary>
    internal bool CopyWatched => _copyWatched;

    /// <summary>Selects the whole text of the viewer, as the select-all key does in it.</summary>
    /// <remarks>A host's own Edit menu, toolbar or context menu calls this; the browser's keys need nothing.</remarks>
    /// <returns>A task that completes when the text is selected.</returns>
    public async Task SelectAllAsync()
    {
        if (RendererInfo.IsInteractive)
        {
            await GuardAsync(module => Void(module, "selectAll"), fallback: false);
        }
    }

    /// <summary>
    /// Puts the selected text on the clipboard, as a copy does: in document order, with a line break between items of a
    /// list and rows of a table, a tab between cells of a row, and an empty line between other blocks; an image is its
    /// alternative text and an inline formula its LaTeX between dollars, as in the Avalonia viewer.
    /// </summary>
    /// <remarks>
    /// It copies nothing when the selection is not all in the viewer. The browser puts text on the clipboard only for a
    /// page in a secure context, and may refuse a page that is not in front.
    /// </remarks>
    /// <returns>Whether there was text and the clipboard took it.</returns>
    public async Task<bool> CopyAsync() =>
        RendererInfo.IsInteractive && await GuardAsync(module => module.InvokeAsync<bool>("copy", _root).AsTask(), fallback: false);

    /// <summary>
    /// Gets the selected text, as <see cref="CopyAsync()"/> would copy it, or an empty text when nothing is selected or
    /// the selection is not all in the viewer.
    /// </summary>
    /// <returns>The selected text.</returns>
    public async Task<string> GetSelectedTextAsync() =>
        RendererInfo.IsInteractive
            ? await GuardAsync(module => module.InvokeAsync<string?>("selectedText", _root).AsTask(), fallback: "") ?? ""
            : "";

    /// <summary>
    /// Has the module take the copies made from the viewer, so they give the text the Avalonia viewer's copy gives. A
    /// selection starts with a press in the viewer, which calls this, so a viewer the user never touches loads nothing.
    /// </summary>
    internal async Task WatchCopyAsync()
    {
        if (!_copyWatched)
        {
            _copyWatched = await GuardAsync(module => Void(module, "watchCopy"), fallback: false);
        }
    }

    /// <summary>
    /// Makes <paramref name="call"/> on the module, which it imports first, and answers what it returns. A failure is
    /// taken as <paramref name="fallback"/>: the module could not load, the viewer left the page, the circuit is gone, or
    /// the call timed out.
    /// </summary>
    private async Task<T> GuardAsync<T>(Func<IJSObjectReference, Task<T>> call, T fallback)
    {
        try
        {
            _module ??= JS.InvokeAsync<IJSObjectReference>("import", ModulePath).AsTask();
            return await call(await _module);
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
        return fallback;
    }

    /// <summary>Calls <paramref name="identifier"/> with the viewer's root, answering <see langword="true"/> once it returns.</summary>
    private async Task<bool> Void(IJSObjectReference module, string identifier)
    {
        await module.InvokeVoidAsync(identifier, _root);
        return true;
    }
}

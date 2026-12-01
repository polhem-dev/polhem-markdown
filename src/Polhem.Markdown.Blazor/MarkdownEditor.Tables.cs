using Microsoft.JSInterop;

namespace Polhem.Markdown.Blazor;

// Pipe tables: aligning one from the host's own command. Tab and Shift+Tab in a table are the script module's keys.
public partial class MarkdownEditor
{
    /// <summary>
    /// Aligns the pipe table the caret is in, as one step to undo: every row gets a bar at each end and its cells are
    /// padded so the bars line up, and the delimiter row is drawn again to the columns' widths, keeping each column's
    /// alignment colons. Nothing happens when the caret is not in a table or the editor is read-only.
    /// </summary>
    /// <remarks>
    /// Width counts a wide character, such as a Chinese one, as two columns, so the table lines up in a monospaced font.
    /// The selection keeps to the text it was in. Tab and Shift+Tab in a table move to the next and the previous cell and
    /// align the table too; Tab in the last cell adds a row.
    /// </remarks>
    /// <returns>A task that completes when the request has reached the page; the edit follows from there.</returns>
    public async Task FormatTableAsync()
    {
        if (_module is not null)
        {
            await _module.InvokeVoidAsync("formatTable", _root);
        }
    }
}

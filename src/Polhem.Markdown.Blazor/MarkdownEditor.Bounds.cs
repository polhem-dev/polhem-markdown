using Microsoft.AspNetCore.Components;
using Polhem.Markdown.Editing;

namespace Polhem.Markdown.Blazor;

// Where the text is on the screen, for a host that places a popup next to it.
public partial class MarkdownEditor
{
    /// <summary>Whether the module reports when the text may have moved, as it was last told.</summary>
    private bool _reportingView;

    /// <summary>
    /// Gets or sets what happens when the text may have moved on the screen: the editor scrolled, the text was laid out
    /// again after an edit, or the editor changed size. Bounds from <see cref="GetTextBoundsAsync"/> taken before it may be
    /// out of date.
    /// </summary>
    /// <remarks>
    /// It follows at most once a frame, and can follow when nothing a host placed has moved. The page only reports it while
    /// it is set.
    /// </remarks>
    [Parameter]
    public EventCallback ViewChanged { get; set; }

    /// <summary>
    /// Gets where <paramref name="length"/> characters from <paramref name="start"/> are on the screen, measured from the
    /// editor's top left corner.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A range over several lines gives the box around all of them. A length of 0 gives the place of a caret at
    /// <paramref name="start"/>: as tall as its line, and 0 wide.
    /// </para>
    /// <para>
    /// A range scrolled out of view gives <see langword="null"/>; of a range partly in view, the box covers the lines in
    /// view. <see cref="ViewChanged"/> tells when to ask again.
    /// </para>
    /// </remarks>
    /// <param name="start">Where the range starts, as an offset in <see cref="Markdown"/>.</param>
    /// <param name="length">How many UTF-16 code units the range covers: 0 for a single place.</param>
    /// <returns>
    /// The box around the range, or <see langword="null"/> when none of it is in view or the editor is not interactive.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">The range is not within the text.</exception>
    public async Task<MarkdownTextBounds?> GetTextBoundsAsync(int start, int length)
    {
        TextRanges.Check(start, length, HostLength);
        if (_module is null)
        {
            return null;
        }
        var box = await InvokeModuleAsync<double[]?>(
            "textBounds", _root, ToTextareaOffset(start), ToTextareaOffset(start + length));
        return box is [var left, var top, var width, var height] ? new MarkdownTextBounds(left, top, width, height) : null;
    }

    /// <summary>Takes the module's word that the text may have moved.</summary>
    internal Task OnViewChangedAsync() => ViewChanged.InvokeAsync();
}

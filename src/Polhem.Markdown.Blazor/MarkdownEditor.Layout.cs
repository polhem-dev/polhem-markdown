using System.Globalization;
using Microsoft.AspNetCore.Components;

namespace Polhem.Markdown.Blazor;

// The layout a prose writer sets (polhem-dev/polhem-markdown#168), as on the Avalonia editor: the line spacing, a text
// column of a reading width, and the space after the line numbers. The stylesheet keeps the text and the layer behind
// it aligned at any of these, as each applies to both.
public partial class MarkdownEditor
{
    /// <summary>A change in line spacing smaller than this is no change.</summary>
    private const double LineSpacingTolerance = 1e-9;

    /// <summary>The line spacing the module last heard of, or 0 for the stylesheet's.</summary>
    private double _sentLineSpacing;

    /// <summary>
    /// Gets or sets the height of a line, as a multiple of the font's natural line height, as on the Avalonia editor:
    /// about 1.25 suits prose. <see langword="null"/>, the default, keeps the stylesheet's line height, 1.5 times the
    /// font size, which <c>--pmd-editor-line-height</c> also sets.
    /// </summary>
    /// <remarks>
    /// The script module measures the font's natural line height, which CSS cannot calculate with, so the spacing applies
    /// once the editor is interactive, and again when a web font loads. A value that is not positive keeps the
    /// stylesheet's.
    /// </remarks>
    [Parameter]
    public double? LineSpacing { get; set; }

    /// <summary>
    /// Gets or sets the widest the text grows, in CSS pixels and without the line numbers, centred in the editor with the
    /// line numbers beside it, as <see cref="MarkdownReader.TextMaxWidth"/> keeps the viewer's text.
    /// <see langword="null"/>, the default, lets the text take the editor's whole width.
    /// </summary>
    /// <remarks>
    /// The scroll bar stays at the edge of the editor. <c>--pmd-editor-text-width</c> also sets the width. A value that is
    /// not positive is no limit.
    /// </remarks>
    [Parameter]
    public double? TextMaxWidth { get; set; }

    /// <summary>
    /// Gets or sets the space between the line numbers and the text, in CSS pixels. <see langword="null"/>, the default,
    /// keeps the stylesheet's 20 pixels, which <c>--pmd-line-number-gap</c> also sets.
    /// </summary>
    /// <remarks>A negative value keeps the stylesheet's.</remarks>
    [Parameter]
    public double? LineNumbersPadding { get; set; }

    /// <summary>The line spacing to send to the module: a positive multiple, or 0 for the stylesheet's.</summary>
    private double LineSpacingFactor => LineSpacing is > 0 and var factor && double.IsFinite(factor) ? factor : 0;

    /// <summary>
    /// The CSS variables of <see cref="TextMaxWidth"/> and <see cref="LineNumbersPadding"/>, for the element that holds the
    /// text, or <see langword="null"/> when neither is set, so the host's own variables apply.
    /// </summary>
    private string? LayoutStyle
    {
        get
        {
            var parts = new List<string>(2);
            if (TextMaxWidth is > 0 and var width && double.IsFinite(width))
            {
                parts.Add("--pmd-editor-text-width:" + Pixels(width));
            }
            if (LineNumbersPadding is >= 0 and var gap && double.IsFinite(gap))
            {
                parts.Add("--pmd-line-number-gap:" + Pixels(gap));
            }
            return parts.Count == 0 ? null : string.Join(';', parts);
        }
    }

    private static string Pixels(double value) => value.ToString("0.###", CultureInfo.InvariantCulture) + "px";

    /// <summary>Tells the module the line spacing, when it changed.</summary>
    private async Task RefreshLineSpacingAsync()
    {
        if (_module is not null && Math.Abs(LineSpacingFactor - _sentLineSpacing) > LineSpacingTolerance)
        {
            _sentLineSpacing = LineSpacingFactor;
            await CallModuleAsync("lineSpacing", _root, _sentLineSpacing);
        }
    }
}

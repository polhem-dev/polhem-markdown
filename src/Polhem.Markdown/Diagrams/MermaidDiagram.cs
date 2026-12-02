using Mermaider;
using Mermaider.Models;

namespace Polhem.Markdown.Diagrams;

/// <summary>
/// Turns the text of a <c>mermaid</c> code block into SVG with Mermaider, which parses, lays out and draws every
/// Mermaid diagram type it supports without a browser or a script, and sanitizes what it writes against an allowlist.
/// </summary>
internal static class MermaidDiagram
{
    /// <summary>The longest diagram source that is drawn; a longer one shows as code.</summary>
    public const int MaxCodeLength = 50_000;

    // NOTE: Mermaider's own limits stay as they are, apart from the input length, which keeps the bound the package had
    // before and stops at a size no hand-written diagram reaches. The viewers build the model on the UI thread, so the
    // deadline is shorter than Mermaider's default.
    private static readonly ResourceLimits s_limits = new()
    {
        MaxInputLength = MaxCodeLength,
        RenderDeadline = TimeSpan.FromSeconds(2),
    };

    /// <summary>
    /// Draws <paramref name="code"/>. Returns <see langword="null"/> for text Mermaider cannot parse, which includes a
    /// type it does not know and a statement it does not support, or a diagram above the limits, so the block shows as
    /// code in every viewer alike.
    /// </summary>
    public static DiagramSvg? TryRender(string code)
    {
        // Drop shadows are filters, which the Avalonia viewer does not draw, so neither viewer gets them.
        var options = new RenderOptions { Elevation = 0, Limits = s_limits };
        string svg;
        try
        {
            svg = MermaidRenderer.RenderSvg(code, options);
        }
        catch (MermaidParseException)
        {
            // A syntax error, an unknown diagram type, or a limit (MermaidResourceLimitException derives from it).
            return null;
        }
        catch (MermaidRenderException)
        {
            // A failure inside Mermaider's layout or drawing of a diagram that parsed.
            return null;
        }
        return DiagramSvg.FromMermaider(svg);
    }
}

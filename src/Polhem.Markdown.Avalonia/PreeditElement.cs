using Avalonia;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using AvaloniaEdit.Rendering;

namespace Polhem.Markdown.Avalonia;

/// <summary>
/// The text an input method is composing, drawn underlined at the caret. It takes no room in the document, so the text
/// and its undo history only change when the composition is committed.
/// </summary>
internal sealed class PreeditElement(string text) : FormattedTextElement(text, 0)
{
    /// <summary>Gets the composed text.</summary>
    public string Composed { get; } = text;

    public override TextRun CreateTextRun(int startVisualColumn, ITextRunConstructionContext context)
    {
        // NOTE: the run only builds its text line here; the underline is drawn by PreeditTextRun.
        base.CreateTextRun(startVisualColumn, context);
        return new PreeditTextRun(this, TextRunProperties);
    }

    /// <summary>
    /// Draws the composed text and a line under it. The line is drawn here instead of through
    /// <see cref="TextDecorations.Underline"/>, because composed text is often in a fallback font, and on iOS the font
    /// that draws Zhuyin reports no underline thickness, so the decoration came out invisible.
    /// </summary>
    private sealed class PreeditTextRun(FormattedTextElement element, TextRunProperties properties)
        : FormattedTextRun(element, properties)
    {
        public override void Draw(DrawingContext drawingContext, Point origin)
        {
            base.Draw(drawingContext, origin);

            var thickness = Math.Max(1, Properties.FontRenderingEmSize / 16);
            var y = origin.Y + Baseline + (thickness * 2);
            var pen = new Pen(Properties.ForegroundBrush, thickness);
            drawingContext.DrawLine(pen, new Point(origin.X, y), new Point(origin.X + Size.Width, y));
        }
    }
}

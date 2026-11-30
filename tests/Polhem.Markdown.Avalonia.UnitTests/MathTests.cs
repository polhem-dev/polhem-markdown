using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Polhem.Markdown.Avalonia.Formulas;
using static Polhem.Markdown.Avalonia.UnitTests.ViewerHost;

namespace Polhem.Markdown.Avalonia.UnitTests;

/// <summary>Math, which the Avalonia viewer lays out with its own font.</summary>
[Collection(HeadlessCollection.Name)]
public class MathTests(HeadlessSession session)
{
    private static FormulaTextPiece Glyph(FormulaView view, string text) =>
        view.Box.Pieces.OfType<FormulaTextPiece>().Single(piece => piece.Content == text);

    [Fact(DisplayName = "Display math is a formula centered on its own")]
    public Task Render_DisplayMath_IsCentered() => session.RunAsync(() =>
    {
        var (_, viewer) = Show("$$\n\\frac{a}{b}\n$$");

        var scroller = Assert.IsType<ScrollViewer>(Assert.Single(Blocks(viewer)));
        var view = Assert.IsType<FormulaView>(scroller.Content);
        Assert.Equal(HorizontalAlignment.Center, view.HorizontalAlignment);
        Assert.True(view.Bounds.Width > 0);
    });

    [Fact(DisplayName = "Inline math is a formula embedded in the line, taking one character")]
    public Task Render_InlineMath_IsEmbedded() => session.RunAsync(() =>
    {
        var (_, viewer) = Show("Area $\\pi r^2$ here.");

        var text = Assert.IsType<MarkdownTextBlock>(Assert.Single(Blocks(viewer)));
        Assert.IsType<FormulaView>(Assert.Single(text.Inlines!.OfType<InlineUIContainer>()).Child);
    });

    [Theory(DisplayName = "An inline formula's baseline sits on the line's, and a deep one makes room below the text")]
    [InlineData("M $x$ M")]
    [InlineData("M $\\frac{a}{b}$ M")]
    [InlineData("M $y_{jjj}$ M")]
    public Task Render_InlineFormula_SitsOnBaseline(string markdown) => session.RunAsync(() =>
    {
        var (_, viewer) = Show(markdown);

        var text = Assert.IsType<MarkdownTextBlock>(Assert.Single(Blocks(viewer)));
        var view = Descendants<FormulaView>(viewer).Single();
        Assert.Equal(text.TextLayout.TextLines[0].Baseline, view.Bounds.Top + view.BaselineFromTop, precision: 0);
        Assert.True(text.Padding.Bottom >= view.Box.Descent - text.FontSize * 0.22 - 0.01);
    });

    [Fact(DisplayName = "A deep inline formula on one line of a paragraph spaces its lines so it covers none of them")]
    public Task Render_DeepInlineFormula_SpacesLines() => session.RunAsync(() =>
    {
        var words = string.Join(" ", Enumerable.Repeat("word", 200));
        var (_, viewer) = Show("M $\\sum_{i=1}^{n}$ " + words);

        var text = Assert.IsType<MarkdownTextBlock>(Assert.Single(Blocks(viewer)));
        var view = Descendants<FormulaView>(viewer).Single();
        var lines = text.TextLayout.TextLines;
        Assert.True(lines.Count > 2);
        var formulaBottom = view.Bounds.Top + view.BaselineFromTop + view.Box.Descent;
        Assert.True(formulaBottom <= lines[0].Height + text.LineSpacing + 0.5, $"{formulaBottom} > {lines[0].Height} + {text.LineSpacing}");
    });

    [Fact(DisplayName = "A formula takes the size of the text it is in, and follows a change of font")]
    public Task Render_Formula_FollowsInheritedFont() => session.RunAsync(() =>
    {
        var (_, viewer) = Show("# Big $x^2$\n\nsmall $x^2$");

        var views = Descendants<FormulaView>(viewer).ToList();
        Assert.True(views[0].Box.Width > views[1].Box.Width);

        var before = views[1].Box;
        viewer.SetValue(global::Avalonia.Controls.Documents.TextElement.FontFamilyProperty, new global::Avalonia.Media.FontFamily("Courier New"));
        global::Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Assert.NotSame(before, views[1].Box);
    });

    [Fact(DisplayName = "A fraction sets its numerator above the bar and its denominator below")]
    public Task Layout_Fraction_StacksParts() => session.RunAsync(() =>
    {
        var (_, viewer) = Show("$$\\frac{a}{b}$$");
        var view = Descendants<FormulaView>(viewer).Single();

        var bar = Assert.Single(view.Box.Pieces.OfType<FormulaRulePiece>()).Area;
        Assert.True(Glyph(view, "a").Origin.Y < bar.Top);
        Assert.True(Glyph(view, "b").Origin.Y > bar.Bottom);
    });

    [Fact(DisplayName = "A superscript is raised and smaller, a subscript lowered")]
    public Task Layout_Scripts_AreRaisedAndLowered() => session.RunAsync(() =>
    {
        var (_, viewer) = Show("$x_i^2$");
        var view = Descendants<FormulaView>(viewer).Single();

        var x = Glyph(view, "x");
        Assert.True(Glyph(view, "2").Origin.Y < x.Origin.Y);
        Assert.True(Glyph(view, "i").Origin.Y > x.Origin.Y);
        Assert.True(Glyph(view, "2").Text.Height < x.Text.Height);
    });

    [Fact(DisplayName = "Limits of a large operator go below and above it on its own, and beside it in a line")]
    public Task Layout_Limits_DependOnDisplay() => session.RunAsync(() =>
    {
        var (_, viewer) = Show("$$\\sum_{k}^{n}$$\n\n$\\sum_{k}^{n}$");
        var views = Descendants<FormulaView>(viewer).ToList();

        var display = views[0];
        Assert.True(Glyph(display, "n").Origin.X < Glyph(display, "∑").Origin.X + Glyph(display, "∑").Text.Width);
        var inline = views[1];
        Assert.True(Glyph(inline, "n").Origin.X >= Glyph(inline, "∑").Origin.X + Glyph(inline, "∑").Text.Width);
    });

    [Fact(DisplayName = "A delimiter grows with a tall content")]
    public Task Layout_Delimiter_Grows() => session.RunAsync(() =>
    {
        var (_, viewer) = Show("$$\\left( \\frac{\\frac{a}{b}}{\\frac{c}{d}} \\right)$$");
        var view = Descendants<FormulaView>(viewer).Single();

        Assert.True(Glyph(view, "(").ScaleY > 1.5);
    });

    [Fact(DisplayName = "Math outside the supported subset shows its source as code")]
    public Task Render_UnsupportedMath_IsCode() => session.RunAsync(() =>
    {
        var (_, viewer) = Show("$\\mathbf{x}$");

        Assert.Empty(Descendants<FormulaView>(viewer));
        Assert.Equal("\\mathbf{x}", Assert.IsType<MarkdownTextBlock>(Assert.Single(Blocks(viewer))).Inlines!.Text);
    });

    [Fact(DisplayName = "A block formula is drawn again in the new text colour when the theme changes")]
    public Task Render_ThemeChanged_BlockFormulaTakesNewColour() => session.RunAsync(() =>
    {
        var (window, viewer) = Show("$$\n\\frac{a}{b}\n$$");
        window.RequestedThemeVariant = ThemeVariant.Light;
        Dispatcher.UIThread.RunJobs();
        var view = Descendants<FormulaView>(viewer).Single();
        var light = Foreground(view);
        Assert.True(HasInk(window, view, light));

        window.RequestedThemeVariant = ThemeVariant.Dark;
        Dispatcher.UIThread.RunJobs();

        var dark = Foreground(view);
        Assert.NotEqual(light, dark);
        Assert.True(HasInk(window, view, dark));
        Assert.False(HasInk(window, view, light));
    });

    [Fact(DisplayName = "A block formula is drawn again when the viewer's text colour changes")]
    public Task Render_ForegroundChanged_BlockFormulaTakesNewColour() => session.RunAsync(() =>
    {
        var (window, viewer) = Show("$$\n\\frac{a}{b}\n$$");
        viewer.SetValue(TextElement.ForegroundProperty, Brushes.Red);
        Dispatcher.UIThread.RunJobs();
        var view = Descendants<FormulaView>(viewer).Single();
        Assert.True(HasInk(window, view, Colors.Red));

        viewer.SetValue(TextElement.ForegroundProperty, Brushes.Blue);
        Dispatcher.UIThread.RunJobs();

        Assert.True(HasInk(window, view, Colors.Blue));
        Assert.False(HasInk(window, view, Colors.Red));
    });

    private static Color Foreground(FormulaView view) =>
        Assert.IsType<ISolidColorBrush>(view.GetValue(TextElement.ForegroundProperty), exactMatch: false).Color;

    /// <summary>Whether some pixel of the drawn formula is <paramref name="colour"/>, give or take its edges' smoothing.</summary>
    private static bool HasInk(Window window, FormulaView view, Color colour)
    {
        for (var y = 0; y < (int)view.Bounds.Height; y++)
        {
            for (var x = 0; x < (int)view.Bounds.Width; x++)
            {
                var pixel = PixelAt(window, view, new Point(x + 0.5, y + 0.5));
                if (Math.Abs(pixel.R - colour.R) + Math.Abs(pixel.G - colour.G) + Math.Abs(pixel.B - colour.B) <= 24)
                {
                    return true;
                }
            }
        }
        return false;
    }
}

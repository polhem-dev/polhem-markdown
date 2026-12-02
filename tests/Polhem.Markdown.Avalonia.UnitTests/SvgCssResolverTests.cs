using Polhem.Markdown.Avalonia.Diagrams;
using Polhem.Markdown.Diagrams;
using Polhem.Markdown.Tests.Shared;

namespace Polhem.Markdown.Avalonia.UnitTests;

public class SvgCssResolverTests
{
    private static readonly Dictionary<string, string> s_palette = new(StringComparer.Ordinal)
    {
        [DiagramSvg.BackgroundProperty] = "#FFFFFF",
        [DiagramSvg.ForegroundProperty] = "#000000",
        [DiagramSvg.AccentProperty] = "#3B82F6",
    };

    [Theory(DisplayName = "The resolving pass leaves no var( or color-mix( in a diagram of any type, which Svg.Skia would draw black")]
    [MemberData(nameof(MermaidSamples.Data), MemberType = typeof(MermaidSamples))]
    public void Resolve_EveryType_LeavesPlainColors(string type, string code)
    {
        var svg = MermaidDiagram.TryRender(code);
        Assert.True(svg is not null, type + " was not drawn");

        var resolved = SvgCssResolver.Resolve(svg.Markup, s_palette);

        Assert.DoesNotContain("var(", resolved, StringComparison.Ordinal);
        Assert.DoesNotContain("color-mix(", resolved, StringComparison.Ordinal);
    }

    [Theory(DisplayName = "color-mix is evaluated in sRGB with premultiplied alpha, as CSS does")]
    [InlineData("color-mix(in srgb, #000000 25%, #ffffff)", "#BFBFBF")]
    [InlineData("color-mix(in srgb, #000 50%, #fff 50%)", "#808080")]
    [InlineData("color-mix(in srgb, #ff0000, #0000ff)", "#800080")]
    [InlineData("color-mix(in srgb, #000000 25%, transparent)", "rgba(0,0,0,0.25)")]
    [InlineData("color-mix(in srgb, rgba(255,0,0,0.5) 50%, #0000ff)", "rgba(85,0,170,0.75)")]
    [InlineData("color-mix(in srgb, #000000 20%, #ffffff 30%)", "rgba(153,153,153,0.5)")]
    [InlineData("color-mix(in srgb, var(--fg) 10%, var(--bg))", "#E6E6E6")]
    [InlineData("color-mix(in srgb, color-mix(in srgb, var(--fg) 50%, var(--bg)) 50%, var(--bg))", "#C0C0C0")]
    public void ResolveText_ColorMix_IsEvaluated(string value, string expected)
    {
        Assert.Equal(expected, SvgCssResolver.ResolveText(value, s_palette));
    }

    [Theory(DisplayName = "What the pass cannot evaluate stays as it is")]
    [InlineData("color-mix(in oklch, #000 50%, #fff)")]
    [InlineData("color-mix(in srgb, red 50%, #fff)")]
    [InlineData("var(--unknown)")]
    [InlineData("color-mix(in srgb, #000 50%")]
    public void ResolveText_Unknown_StaysAsIs(string value)
    {
        Assert.Equal(value, SvgCssResolver.ResolveText(value, s_palette));
    }

    [Fact(DisplayName = "The pass rewrites attribute values only, not text and not data attributes")]
    public void Resolve_Text_IsKept()
    {
        const string Svg = "<svg xmlns=\"http://www.w3.org/2000/svg\"><text fill=\"var(--fg)\" data-label=\"var(--fg)\">var(--fg)</text></svg>";

        Assert.Equal("<svg xmlns=\"http://www.w3.org/2000/svg\"><text fill=\"#000000\" data-label=\"var(--fg)\">var(--fg)</text></svg>",
            SvgCssResolver.Resolve(Svg, s_palette));
    }
}

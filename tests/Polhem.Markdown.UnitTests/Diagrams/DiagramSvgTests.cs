using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Mermaider;
using Mermaider.Models;
using Polhem.Markdown.Diagrams;
using Polhem.Markdown.Tests.Shared;

namespace Polhem.Markdown.UnitTests.Diagrams;

public partial class DiagramSvgTests
{
    [Fact(DisplayName = "There is a sample of every diagram type Mermaider draws, so the viewers' tests cover each one")]
    public void Samples_CoverEveryType()
    {
        Assert.Equal(Enum.GetValues<DiagramType>().Order(), MermaidSamples.All.Keys.Order());
    }

    [Theory(DisplayName = "Each sample is a diagram of the type it stands for")]
    [MemberData(nameof(MermaidSamples.Data), MemberType = typeof(MermaidSamples))]
    public void Sample_IsOfItsType(string type, string code)
    {
        // Mermaider refuses a diagram whose type is not allowed, so it draws this one only if the type is right.
        var options = new RenderOptions { AllowedDiagrams = Enum.Parse<DiagramTypes>(type) };

        Assert.StartsWith("<svg", MermaidRenderer.RenderSvg(code, options), StringComparison.Ordinal);
    }

    [Theory(DisplayName = "Every type is drawn with no style, and with colors only from the palette the viewer sets")]
    [MemberData(nameof(MermaidSamples.Data), MemberType = typeof(MermaidSamples))]
    public void TryRender_EveryType_UsesOnlyThePalette(string type, string code)
    {
        var svg = MermaidDiagram.TryRender(code);

        Assert.True(svg is not null, type + " was not drawn");
        var root = XElement.Parse(svg.Markup);
        Assert.Equal(svg.Width, double.Parse(root.Attribute("width")!.Value, CultureInfo.InvariantCulture));
        Assert.Equal(svg.Height, double.Parse(root.Attribute("height")!.Value, CultureInfo.InvariantCulture));
        var elements = root.DescendantsAndSelf().ToList();
        Assert.DoesNotContain(elements, element => element.Name.LocalName is "style" or "script");
        var attributes = elements.Attributes().Where(attribute => !DiagramSvg.IsTextAttribute(attribute)).ToList();
        Assert.DoesNotContain(attributes, attribute => attribute.Name.LocalName == "style" || attribute.Name.LocalName.StartsWith("on", StringComparison.OrdinalIgnoreCase));
        var properties = attributes.SelectMany(attribute => VariablePattern().Matches(attribute.Value)).Select(match => match.Value).ToHashSet();
        Assert.Subset(new HashSet<string> { "var(--bg)", "var(--fg)", "var(--accent)" }, properties);
        Assert.DoesNotContain(attributes, attribute => attribute.Value.Contains("rem", StringComparison.Ordinal) && RemPattern().IsMatch(attribute.Value));
        Assert.Contains(elements.Where(element => element.Name.LocalName == "text"), text => text.Attribute("font-family") is not null);
    }

    [Fact(DisplayName = "The same diagram gives the same markup")]
    public void TryRender_SameDiagram_SameMarkup()
    {
        Assert.Equal(MermaidDiagram.TryRender("flowchart TD\n  A --> B")!.Markup, MermaidDiagram.TryRender("flowchart TD\n  A --> B")!.Markup);
    }

    [Fact(DisplayName = "Numbers are written with a period, whatever the current culture")]
    public void TryRender_Culture_IsInvariant()
    {
        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("de-DE");
        try
        {
            var svg = MermaidDiagram.TryRender("flowchart LR\n  A[One and a half] --> B")!;

            Assert.DoesNotContain(",", XElement.Parse(svg.Markup).Attribute("viewBox")!.Value, StringComparison.Ordinal);
            Assert.DoesNotMatch("(x|y|width|height)=\"[0-9]+,[0-9]", svg.Markup);
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Theory(DisplayName = "Custom properties expand to their values, rem to px, down to the palette, which loses its fallback")]
    [InlineData("var(--a)", "var(--fg)")]
    [InlineData("color-mix(in srgb, var(--a) 10%, var(--bg))", "color-mix(in srgb, var(--fg) 10%, var(--bg))")]
    [InlineData("var(--size)", "14px")]
    [InlineData("var(--muted, var(--a))", "var(--fg)")]
    [InlineData("var(--accent, var(--fg))", "var(--accent)")]
    [InlineData("#fff", "#fff")]
    public void Expand_Properties_ReachThePalette(string value, string expected)
    {
        var properties = new Dictionary<string, string> { ["--a"] = "var(--fg)", ["--size"] = ".875rem", ["--line"] = "red" };

        Assert.Equal(expected, DiagramSvg.Expand(value, properties, 0));
    }

    [Theory(DisplayName = "A property with no value and no fallback, or that refers to itself, cannot be expanded")]
    [InlineData("var(--missing)")]
    [InlineData("var(--loop)")]
    [InlineData("var(--a")]
    public void Expand_Unresolvable_IsNull(string value)
    {
        Assert.Null(DiagramSvg.Expand(value, new Dictionary<string, string> { ["--loop"] = "var(--loop)" }, 0));
    }

    [Theory(DisplayName = "Style rules become attributes of the elements they select, a class's over an element name's")]
    [InlineData("<text/><text class=\"mono\"/>", "text { font-family: A; } .mono { font-family: B; }", "A,B")]
    [InlineData("<text class=\"mono\"/>", ".mono { font-family: B; } text { font-family: A; }", "B")]
    public void FromMermaider_Rules_BecomeAttributes(string body, string css, string expected)
    {
        var svg = DiagramSvg.FromMermaider("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"10\" height=\"10\"><style>" + css + "</style>" + body + "</svg>")!;

        Assert.Equal(expected, string.Join(",", XElement.Parse(svg.Markup).Elements().Select(text => text.Attribute("font-family")!.Value)));
    }

    [Theory(DisplayName = "An SVG whose style cannot be turned into attributes is not drawn")]
    [InlineData("@media print { text { a: b } }")]
    [InlineData("/* note */ text { a: b }")]
    [InlineData("text { a: b")]
    [InlineData("text { a: b } stray")]
    [InlineData("g text { a: b }")]
    [InlineData("text.mono { a: b }")]
    [InlineData("text { a }")]
    [InlineData("text { fill: var(--missing) }")]
    public void FromMermaider_UnsupportedStyle_IsNull(string css)
    {
        Assert.Null(DiagramSvg.FromMermaider("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"10\" height=\"10\"><style>" + css + "</style><text/></svg>"));
    }

    [Theory(DisplayName = "An SVG with an element or attribute that reaches outside it, or runs a script, is not drawn")]
    [InlineData("<image width=\"1\" height=\"1\"/>")]
    [InlineData("<use/>")]
    [InlineData("<foreignObject/>")]
    [InlineData("<script/>")]
    [InlineData("<pattern/>")]
    [InlineData("<rect xmlns=\"urn:other\"/>")]
    [InlineData("<a href=\"https://example.com/\"/>")]
    [InlineData("<g xmlns:x=\"http://www.w3.org/1999/xlink\" x:href=\"#a\"/>")]
    [InlineData("<rect onclick=\"run()\"/>")]
    [InlineData("<rect fill=\"url(https://example.com/a.svg#p)\"/>")]
    [InlineData("<rect fill=\"url( 'x.svg#p')\"/>")]
    [InlineData("<rect filter=\"url(data:image/svg+xml,a)\"/>")]
    public void FromMermaider_ElementOutsideAllowlist_IsNull(string body)
    {
        Assert.Null(DiagramSvg.FromMermaider("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"10\" height=\"10\">" + body + "</svg>"));
    }

    [Theory(DisplayName = "References to elements of the same SVG, and the diagram's own text in data attributes, are kept")]
    [InlineData("<rect fill=\"url(#gradient)\"/>")]
    [InlineData("<path marker-end=\"url( '#arrow')\"/>")]
    [InlineData("<g data-label=\"url(https://example.com/) onload\"/>")]
    public void FromMermaider_LocalReference_IsKept(string body)
    {
        Assert.NotNull(DiagramSvg.FromMermaider("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"10\" height=\"10\">" + body + "</svg>"));
    }

    [GeneratedRegex(@"var\([^)]*\)")]
    private static partial Regex VariablePattern();

    [GeneratedRegex(@"\drem\b")]
    private static partial Regex RemPattern();
}

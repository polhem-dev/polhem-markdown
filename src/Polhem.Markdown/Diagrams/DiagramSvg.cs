using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace Polhem.Markdown.Diagrams;

/// <summary>
/// A diagram as SVG markup that both viewers show as it is: the Blazor viewer and <see cref="MarkdownHtml"/> write it
/// into the page, and the Avalonia viewer resolves its colors and draws it with Svg.Skia.
/// </summary>
/// <param name="Markup">
/// The SVG element, with no <c>style</c> element or attribute. Its colors are written in terms of
/// <see cref="BackgroundProperty"/>, <see cref="ForegroundProperty"/> and <see cref="AccentProperty"/>, which whoever
/// shows it defines: the viewer's stylesheet in a page, the Avalonia viewer from its own colors.
/// </param>
/// <param name="Width">The width the diagram was laid out at, in CSS pixels.</param>
/// <param name="Height">The height the diagram was laid out at, in CSS pixels.</param>
internal sealed partial record DiagramSvg(string Markup, double Width, double Height)
{
    /// <summary>The custom property for the background the diagram is drawn on.</summary>
    public const string BackgroundProperty = "--bg";

    /// <summary>The custom property for the text color, which most other colors are mixed from.</summary>
    public const string ForegroundProperty = "--fg";

    /// <summary>The custom property for the accent color, for highlights and group headers.</summary>
    public const string AccentProperty = "--accent";

    private static readonly string[] s_palette = [BackgroundProperty, ForegroundProperty, AccentProperty];

    // The elements Mermaider draws with. The Avalonia viewer hands the SVG to Svg.Skia, which hostile SVG can crash
    // through references and nesting (maintainers/adr/adr-001-svg-from-trusted-hosts.md); none of these refer to
    // other content except through `url(#id)` to a gradient or a marker.
    // A string set compares ordinally by default.
    private static readonly HashSet<string> s_elements =
    [
        "svg", "title", "desc", "defs", "style", "g", "path", "rect", "circle", "ellipse", "line", "polyline", "polygon",
        "text", "tspan", "marker", "linearGradient", "radialGradient", "stop",
    ];

    private static readonly XNamespace s_svgNamespace = "http://www.w3.org/2000/svg";

    // Mermaider sizes its text in rem and lays it out for 16 px to the rem, whatever the page's root font size.
    private const double PixelsPerRem = 16;

    // Values refer to each other a few levels deep (a role to the palette, a font size to a ratio); more is a cycle.
    private const int MaxDepth = 16;

    /// <summary>
    /// Turns Mermaider's SVG into the model's. Returns <see langword="null"/> when the SVG does not have the form this
    /// method expects, so the block shows as code.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Mermaider sets its palette as custom properties in the root element's <c>style</c> attribute (<c>--bg</c>,
    /// <c>--fg</c>, <c>--line</c>, <c>--accent</c>), derives roles and font sizes from it in a <c>style</c> element, and
    /// refers to those in attributes, such as <c>fill="var(--_node-fill)"</c>. A <c>style</c> element in a page applies
    /// to the whole page, and a page's own custom properties, such as a <c>--muted</c> of its theme, would reach the
    /// diagram. So this method:
    /// </para>
    /// <list type="bullet">
    /// <item>replaces every custom property in the attributes with its value, down to the three of the palette, and
    /// drops the rest of Mermaider's palette, whose defaults derive from the text color too;</item>
    /// <item>turns the <c>rem</c> lengths of those values into pixels;</item>
    /// <item>applies the other rules of the <c>style</c> element, such as the font family of <c>text</c>, as attributes
    /// of the elements they select, then removes the element and the root's <c>style</c> attribute.</item>
    /// </list>
    /// <para>
    /// A rule with a selector other than an element name or a single class, an at-rule, or a custom property that has
    /// neither a value nor a fallback makes it return <see langword="null"/>. So does an element Mermaider does not draw
    /// with, such as <c>image</c>, <c>use</c> or <c>foreignObject</c>, an <c>href</c> or event attribute, or a
    /// <c>url()</c> to anything but an element of the same SVG.
    /// </para>
    /// </remarks>
    public static DiagramSvg? FromMermaider(string svg)
    {
        if (Load(svg) is not { } root || Length(root, "width") is not { } width || Length(root, "height") is not { } height
            || !root.DescendantsAndSelf().All(IsAllowed) || TakeRules(root) is not { } rules)
        {
            return null;
        }

        var properties = rules
            .SelectMany(rule => rule.Declarations)
            .Where(declaration => IsCustomProperty(declaration.Property))
            .GroupBy(declaration => declaration.Property, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Last().Value, StringComparer.Ordinal);

        var attributes = root.DescendantsAndSelf().Attributes()
            .Where(attribute => !IsTextAttribute(attribute) && attribute.Value.Contains("var(", StringComparison.Ordinal))
            .ToList();
        foreach (var attribute in attributes)
        {
            if (Expand(attribute.Value, properties, 0) is not { } value)
            {
                return null;
            }
            attribute.Value = value;
        }

        return ApplyRules(root, rules, properties)
            ? new DiagramSvg(root.ToString(SaveOptions.DisableFormatting), width, height)
            : null;
    }

    /// <summary>
    /// <paramref name="text"/> with every <c>var()</c> replaced by its value, except those of the palette, which lose
    /// any fallback. Returns <see langword="null"/> for a property with neither a value nor a fallback.
    /// </summary>
    internal static string? Expand(string text, IReadOnlyDictionary<string, string> properties, int depth)
    {
        if (depth > MaxDepth)
        {
            return null;
        }
        var expanded = new StringBuilder(text.Length);
        var index = 0;
        while (text.IndexOf("var(", index, StringComparison.Ordinal) is var start and >= 0)
        {
            var close = CssRule.MatchingParenthesis(text, start + "var".Length);
            if (close < 0 || Variable(text[(start + "var(".Length)..close], properties, depth) is not { } value)
            {
                return null;
            }
            expanded.Append(text, index, start - index).Append(value);
            index = close + 1;
        }
        return expanded.Append(text, index, text.Length - index).ToString();
    }

    /// <summary>The value of one <c>var()</c>, given what is between its parentheses.</summary>
    private static string? Variable(string arguments, IReadOnlyDictionary<string, string> properties, int depth)
    {
        var comma = arguments.IndexOf(',', StringComparison.Ordinal);
        var name = (comma < 0 ? arguments : arguments[..comma]).Trim();
        if (s_palette.Contains(name, StringComparer.Ordinal))
        {
            return "var(" + name + ")";
        }
        if (properties.TryGetValue(name, out var declared))
        {
            return Expand(RemPattern().Replace(declared, Pixels), properties, depth + 1);
        }
        return comma < 0 ? null : Expand(arguments[(comma + 1)..].Trim(), properties, depth + 1);
    }

    private static XElement? Load(string svg)
    {
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
        try
        {
            using var reader = XmlReader.Create(new StringReader(svg), settings);
            return XDocument.Load(reader, LoadOptions.PreserveWhitespace).Root is { Name.LocalName: "svg" } root ? root : null;
        }
        catch (XmlException)
        {
            return null;
        }
    }

    /// <summary>Removes the style elements and the root's style attribute, and returns the elements' rules.</summary>
    private static List<CssRule>? TakeRules(XElement root)
    {
        var rules = new List<CssRule>();
        foreach (var style in root.Descendants(root.Name.Namespace + "style").ToList())
        {
            if (CssRule.ParseAll(style.Value) is not { } parsed)
            {
                return null;
            }
            rules.AddRange(parsed);
            style.Remove();
        }
        root.Attribute("style")?.Remove();
        return rules;
    }

    /// <summary>Sets the declarations of each rule, other than custom properties, on the elements it selects.</summary>
    private static bool ApplyRules(XElement root, List<CssRule> rules, IReadOnlyDictionary<string, string> properties)
    {
        // An element name selects less specifically than a class, so its rules go first and a class's win, as in CSS.
        foreach (var rule in rules.OrderBy(rule => rule.Selector.StartsWith('.') ? 1 : 0))
        {
            if (Selected(root, rule.Selector) is not { } elements)
            {
                return false;
            }
            foreach (var (property, value) in rule.Declarations.Where(declaration => !IsCustomProperty(declaration.Property)))
            {
                if (Expand(value, properties, 0) is not { } expanded)
                {
                    return false;
                }
                elements.ForEach(element => element.SetAttributeValue(property, expanded));
            }
        }
        return true;
    }

    private static bool IsCustomProperty(string property) => property.StartsWith("--", StringComparison.Ordinal);

    /// <summary>
    /// Whether an element is one Mermaider draws with, in the SVG namespace, with no attribute that refers to anything
    /// but an element of the same SVG.
    /// </summary>
    private static bool IsAllowed(XElement element) =>
        element.Name.Namespace == s_svgNamespace && s_elements.Contains(element.Name.LocalName)
        && element.Attributes().All(attribute => attribute.IsNamespaceDeclaration || IsTextAttribute(attribute)
            || (!attribute.Name.LocalName.Contains("href", StringComparison.Ordinal)
                && !attribute.Name.LocalName.StartsWith("on", StringComparison.OrdinalIgnoreCase)
                && !ExternalReferencePattern().IsMatch(attribute.Value)));

    /// <summary>Whether an attribute holds the diagram's own text, such as a label, rather than a presentation value.</summary>
    internal static bool IsTextAttribute(XAttribute attribute) =>
        attribute.Name.LocalName.StartsWith("data-", StringComparison.Ordinal) || attribute.Name.LocalName.StartsWith("aria-", StringComparison.Ordinal);

    /// <summary>
    /// The elements a selector picks: <c>svg</c> the root, another element name every element of that name, and
    /// <c>.name</c> every element with that class. Returns <see langword="null"/> for any other selector.
    /// </summary>
    private static List<XElement>? Selected(XElement root, string selector)
    {
        if (selector == "svg")
        {
            return [root];
        }
        if (SimpleNamePattern().IsMatch(selector))
        {
            return root.Descendants().Where(element => element.Name.LocalName == selector).ToList();
        }
        if (selector.StartsWith('.') && SimpleNamePattern().IsMatch(selector[1..]))
        {
            var name = selector[1..];
            return root.DescendantsAndSelf()
                .Where(element => element.Attribute("class")?.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries).Contains(name, StringComparer.Ordinal) == true)
                .ToList();
        }
        return null;
    }

    private static double? Length(XElement root, string name) =>
        double.TryParse(root.Attribute(name)?.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
        && double.IsFinite(value) && value > 0
            ? value
            : null;

    private static string Pixels(Match match) =>
        (double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) * PixelsPerRem).ToString("0.###", CultureInfo.InvariantCulture) + "px";

    [GeneratedRegex(@"(?<![\w.-])(\d+(?:\.\d+)?|\.\d+)rem\b")]
    private static partial Regex RemPattern();

    // `url(` followed by anything but `#`, with optional spaces and quotes, as CSS allows.
    [GeneratedRegex(@"url\(\s*['""]?\s*[^\s#'""]", RegexOptions.IgnoreCase)]
    private static partial Regex ExternalReferencePattern();

    [GeneratedRegex(@"^[A-Za-z_][\w-]*$")]
    private static partial Regex SimpleNamePattern();
}

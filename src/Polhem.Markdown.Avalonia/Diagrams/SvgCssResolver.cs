using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace Polhem.Markdown.Avalonia.Diagrams;

/// <summary>
/// Rewrites a diagram's SVG so that every color in it is a plain value, for Svg.Skia, which does not evaluate
/// <c>color-mix()</c>: drawn directly, every fill mixed with it comes out black.
/// </summary>
/// <remarks>
/// <para>
/// The model's SVG writes its colors with the three custom properties of its palette (see
/// <see cref="Polhem.Markdown.Diagrams.DiagramSvg"/>), mostly mixed with <c>color-mix(in srgb, …)</c>. This pass
/// replaces each <c>var()</c> with the viewer's color for it and evaluates each mix to a color, repeating until nothing
/// changes, since mixes nest. It rewrites attribute values only, never text content, and leaves <c>data-*</c> and
/// <c>aria-*</c> attributes, which carry the diagram's own text, as they are.
/// </para>
/// <para>
/// It relies on how Mermaider writes its colors: <c>color-mix()</c> only <c>in srgb</c>, and colors as hex,
/// <c>rgb()</c>/<c>rgba()</c> or <c>transparent</c>. An expression it cannot evaluate stays as it is.
/// <c>SvgCssResolverTests</c> resolves a diagram of every type and fails if any <c>var(</c> or <c>color-mix(</c> is
/// left, which is how a change in Mermaider's output would show.
/// </para>
/// </remarks>
internal static partial class SvgCssResolver
{
    // Mixes nest a few levels (a mix of a mix of the palette); more passes than this means something is wrong.
    private const int MaxPasses = 8;
    private const int MaxDepth = 32;

    /// <summary>The SVG with <paramref name="palette"/> (such as <c>--fg</c>) put in and its color mixes evaluated.</summary>
    public static string Resolve(string svg, IReadOnlyDictionary<string, string> palette)
    {
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
        XElement root;
        using (var reader = XmlReader.Create(new StringReader(svg), settings))
        {
            root = XDocument.Load(reader, LoadOptions.PreserveWhitespace).Root!;
        }

        foreach (var attribute in root.DescendantsAndSelf().Attributes())
        {
            var name = attribute.Name.LocalName;
            if (!name.StartsWith("data-", StringComparison.Ordinal) && !name.StartsWith("aria-", StringComparison.Ordinal)
                && (attribute.Value.Contains("var(", StringComparison.Ordinal) || attribute.Value.Contains("color-mix(", StringComparison.Ordinal)))
            {
                attribute.Value = ResolveText(attribute.Value, palette);
            }
        }
        return root.ToString(SaveOptions.DisableFormatting);
    }

    /// <summary>Replaces every <c>var()</c> and <c>color-mix()</c> in <paramref name="text"/> that can be evaluated.</summary>
    internal static string ResolveText(string text, IReadOnlyDictionary<string, string> table)
    {
        for (var pass = 0; pass < MaxPasses; pass++)
        {
            var resolved = ReplaceFunctions(text, table);
            if (resolved == text)
            {
                break;
            }
            text = resolved;
        }
        return text;
    }

    private static string ReplaceFunctions(string text, IReadOnlyDictionary<string, string> table)
    {
        var result = new StringBuilder(text.Length);
        var index = 0;
        while (NextFunction(text, index) is var (start, name))
        {
            var open = start + name.Length;
            var close = MatchingParenthesis(text, open);
            if (close < 0)
            {
                break;
            }
            result.Append(text, index, start - index);
            result.Append(Evaluate(name, text[(open + 1)..close], table, 0) ?? text[start..(close + 1)]);
            index = close + 1;
        }
        return result.Append(text, index, text.Length - index).ToString();
    }

    /// <summary>The value of <paramref name="expression"/> when it is one function call, or the expression itself.</summary>
    private static string? Value(string expression, IReadOnlyDictionary<string, string> table, int depth)
    {
        expression = expression.Trim();
        if (NextFunction(expression, 0) is not (0, var name))
        {
            return expression;
        }
        var close = MatchingParenthesis(expression, name.Length);
        return close == expression.Length - 1 ? Evaluate(name, expression[(name.Length + 1)..close], table, depth + 1) : expression;
    }

    private static string? Evaluate(string name, string arguments, IReadOnlyDictionary<string, string> table, int depth)
    {
        if (depth > MaxDepth)
        {
            return null;
        }
        var parts = SplitArguments(arguments);
        if (name == "var")
        {
            if (table.TryGetValue(parts[0].Trim(), out var value))
            {
                return Value(value, table, depth);
            }
            // The fallback is everything after the first comma, commas included.
            var comma = arguments.IndexOf(',', StringComparison.Ordinal);
            return comma < 0 ? null : Value(arguments[(comma + 1)..], table, depth);
        }

        if (parts.Count != 3 || parts[0].Trim() != "in srgb"
            || MixOperand(parts[1], table, depth) is not var (first, firstPercent)
            || MixOperand(parts[2], table, depth) is not var (second, secondPercent))
        {
            return null;
        }
        return Mix(first, firstPercent, second, secondPercent);
    }

    private static (SrgbColor Color, double? Percent)? MixOperand(string operand, IReadOnlyDictionary<string, string> table, int depth)
    {
        operand = operand.Trim();
        double? percent = null;
        if (TrailingPercent().Match(operand) is { Success: true } match)
        {
            percent = double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
            operand = operand[..match.Index].Trim();
        }
        return Value(operand, table, depth) is { } value && SrgbColor.Parse(value) is { } color ? (color, percent) : null;
    }

    /// <summary>
    /// <c>color-mix(in srgb, first p1, second p2)</c> as CSS Color 5 defines it: a missing percentage is the rest of
    /// 100, the two are scaled to add up to 100, a sum below 100 lowers the alpha, and colors mix premultiplied.
    /// </summary>
    private static string? Mix(SrgbColor first, double? firstPercent, SrgbColor second, double? secondPercent)
    {
        var p1 = firstPercent ?? (secondPercent is { } q ? 100 - q : 50);
        var p2 = secondPercent ?? 100 - p1;
        var sum = p1 + p2;
        if (p1 < 0 || p2 < 0 || sum <= 0)
        {
            return null;
        }
        var alphaScale = Math.Min(sum, 100) / 100;
        p1 /= sum;
        p2 /= sum;

        var alpha = first.A * p1 + second.A * p2;
        double Channel(double a, double b) => alpha == 0 ? 0 : (a * first.A * p1 + b * second.A * p2) / alpha;
        return new SrgbColor(Channel(first.R, second.R), Channel(first.G, second.G), Channel(first.B, second.B), alpha * alphaScale).ToCss();
    }

    private static (int Start, string Name)? NextFunction(string text, int from)
    {
        var variable = text.IndexOf("var(", from, StringComparison.Ordinal);
        var mix = text.IndexOf("color-mix(", from, StringComparison.Ordinal);
        if (mix >= 0 && (variable < 0 || mix < variable))
        {
            return (mix, "color-mix");
        }
        return variable >= 0 ? (variable, "var") : null;
    }

    private static int MatchingParenthesis(string text, int open)
    {
        var depth = 0;
        for (var index = open; index < text.Length; index++)
        {
            if (text[index] == '(')
            {
                depth++;
            }
            else if (text[index] == ')' && --depth == 0)
            {
                return index;
            }
        }
        return -1;
    }

    private static List<string> SplitArguments(string arguments)
    {
        var parts = new List<string>();
        var depth = 0;
        var start = 0;
        for (var index = 0; index < arguments.Length; index++)
        {
            switch (arguments[index])
            {
                case '(':
                    depth++;
                    break;
                case ')':
                    depth--;
                    break;
                case ',' when depth == 0:
                    parts.Add(arguments[start..index]);
                    start = index + 1;
                    break;
            }
        }
        parts.Add(arguments[start..]);
        return parts;
    }

    [GeneratedRegex(@"\s(\d+(?:\.\d+)?)%$")]
    private static partial Regex TrailingPercent();
}

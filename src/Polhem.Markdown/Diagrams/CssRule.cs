namespace Polhem.Markdown.Diagrams;

/// <summary>One selector of a plain CSS rule and its declarations, as Mermaider writes them in a diagram's style element.</summary>
internal sealed record CssRule(string Selector, IReadOnlyList<(string Property, string Value)> Declarations)
{
    /// <summary>
    /// The rules of <paramref name="css"/>, one for each selector of a selector list. Returns <see langword="null"/> for
    /// CSS that is not a list of plain rules: an at-rule, a nested rule, a comment, or a declaration without a colon.
    /// </summary>
    public static List<CssRule>? ParseAll(string css)
    {
        var rules = new List<CssRule>();
        var index = 0;
        while (css.IndexOf('{', index) is var open and >= 0)
        {
            var close = css.IndexOf('}', open);
            var selectors = css[index..open];
            if (close < 0 || css.IndexOf('{', open + 1, close - open - 1) >= 0 || string.IsNullOrWhiteSpace(selectors)
                || selectors.Contains('@', StringComparison.Ordinal) || css.AsSpan(index, close - index).Contains("/*", StringComparison.Ordinal)
                || ParseDeclarations(css[(open + 1)..close]) is not { } declarations)
            {
                return null;
            }
            rules.AddRange(selectors.Split(',').Select(selector => new CssRule(selector.Trim(), declarations)));
            index = close + 1;
        }
        return string.IsNullOrWhiteSpace(css[index..]) ? rules : null;
    }

    /// <summary>The index of the parenthesis that closes the one at <paramref name="open"/>, or -1.</summary>
    public static int MatchingParenthesis(string text, int open)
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

    private static List<(string Property, string Value)>? ParseDeclarations(string body)
    {
        var declarations = new List<(string, string)>();
        var depth = 0;
        var start = 0;
        for (var index = 0; index <= body.Length; index++)
        {
            var character = index < body.Length ? body[index] : ';';
            depth += character switch { '(' => 1, ')' => -1, _ => 0 };
            if (character != ';' || depth != 0)
            {
                continue;
            }
            var declaration = body[start..index];
            start = index + 1;
            if (string.IsNullOrWhiteSpace(declaration))
            {
                continue;
            }
            var colon = declaration.IndexOf(':', StringComparison.Ordinal);
            if (colon <= 0)
            {
                return null;
            }
            declarations.Add((declaration[..colon].Trim(), declaration[(colon + 1)..].Trim()));
        }
        return declarations;
    }
}

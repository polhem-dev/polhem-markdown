using System.Globalization;
using Polhem.Markdown.Formulas;
using Polhem.Markdown.Model;

namespace Polhem.Markdown.Output;

internal sealed partial class HtmlWriter
{
    private readonly HashSet<Type> _writtenFormulas = [];
    private readonly Dictionary<Uri, string> _imageSources = [];

    /// <summary>The formula part types written so far.</summary>
    public IReadOnlySet<Type> WrittenFormulaTypes => _writtenFormulas;

    /// <summary>
    /// Writes a code block with its language above it, and each highlighted token in a span whose class names its kind.
    /// The viewer's button that copies the code is left out.
    /// </summary>
    private void CodeBlock(CodeBlockNode code)
    {
        _html.Append("<div class=\"pmd-code\"><div class=\"pmd-code-header\"><span class=\"pmd-code-lang\">");
        Text(code.Language);
        _html.Append("</span></div><pre><code>");
        var position = 0;
        foreach (var token in code.Tokens)
        {
            if (token.Start > position)
            {
                Text(code.Code[position..token.Start]);
            }
            _html.Append("<span class=\"").Append(ViewerMarkup.TokenClass(token.Kind)).Append("\">");
            Text(code.Code.Substring(token.Start, token.Length));
            _html.Append("</span>");
            position = token.End;
        }
        if (position < code.Code.Length)
        {
            Text(code.Code[position..]);
        }
        _html.Append("</code></pre></div>");
    }

    /// <summary>Writes a diagram as inline SVG, as the viewer does.</summary>
    private void Diagram(DiagramNode diagram) =>
        _html.Append("<div class=\"pmd-diagram\">").Append(diagram.Svg.Markup).Append("</div>");

    /// <summary>Writes a formula as MathML, which the browser lays out with no script, its LaTeX source as an annotation.</summary>
    private void Formula(IFormulaItem formula, string source, bool display) =>
        _html.Append(MathMlWriter.Write(formula, source, display, _writtenFormulas));

    /// <summary>
    /// Writes an image, inside a <c>picture</c> when it has a source for a dark or a light theme, as the viewer does.
    /// Unlike the viewer's, the image is not loaded lazily, so that a page printed at once has every image in it.
    /// </summary>
    private void Image(ImageNode image)
    {
        var themed = image.DarkSource is not null || image.LightSource is not null;
        if (themed)
        {
            _html.Append("<picture>");
            ThemeSource("(prefers-color-scheme: dark)", image.DarkSource);
            ThemeSource("(prefers-color-scheme: light)", image.LightSource);
        }
        _html.Append("<img class=\"pmd-img\"");
        Attribute("src", ImageSource(image.Source));
        Attribute("alt", image.AlternativeText);
        if (image.Title is { } title)
        {
            Attribute("title", title);
        }
        _html.Append(" referrerpolicy=\"no-referrer\"");
        if (image.Width is { } width)
        {
            Attribute("width", width.ToString(CultureInfo.InvariantCulture));
        }
        if (image.Height is { } height)
        {
            Attribute("height", height.ToString(CultureInfo.InvariantCulture));

            // As in the viewer: with a width, the height bounds the image and the stylesheet lets it follow the
            // proportions.
            if (image.Width is not null)
            {
                Attribute("style", "max-height:" + height.ToString(CultureInfo.InvariantCulture) + "px");
            }
        }
        _html.Append('>');
        if (themed)
        {
            _html.Append("</picture>");
        }
    }

    private void ThemeSource(string media, Uri? source)
    {
        if (source is null)
        {
            return;
        }
        _html.Append("<source");
        Attribute("media", media);
        Attribute("srcset", ImageSource(source));
        _html.Append('>');
    }

    /// <summary>
    /// The URI an image is written with: the <c>data:</c> URI of the bytes the host returns for it, or its own. Each source
    /// is asked for once, however often the document shows it.
    /// </summary>
    private string ImageSource(Uri source)
    {
        if (_options.ImageContent is not { } content)
        {
            return source.AbsoluteUri;
        }
        if (!_imageSources.TryGetValue(source, out var written))
        {
            written = content(source)?.ToDataUri() ?? source.AbsoluteUri;
            _imageSources.Add(source, written);
        }
        return written;
    }
}

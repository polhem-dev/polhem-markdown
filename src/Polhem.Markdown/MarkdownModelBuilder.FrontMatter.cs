using Markdig.Syntax;
using Polhem.Markdown.Highlighting;
using Polhem.Markdown.Model;

namespace Polhem.Markdown;

internal sealed partial class MarkdownModelBuilder
{
    private static readonly string[] s_authorKeys = ["author", "authors"];
    private static readonly string[] s_tagKeys = ["tags", "categories"];

    /// <summary>
    /// The front matter block, when the options show it: its fields, or its source as code when they cannot be read.
    /// Front matter with no fields shows nothing.
    /// </summary>
    private BlockNode? FrontMatter(LeafBlock block)
    {
        if (!_options.ShowFrontMatter || _frontMatter is not { Format: not MarkdownFrontMatterFormat.None } frontMatter)
        {
            return null;
        }
        var range = Range(block);
        if (frontMatter.IsMalformed)
        {
            var language = frontMatter.Format == MarkdownFrontMatterFormat.Toml ? "toml" : "yaml";
            var code = block.Lines.ToString();
            return new CodeBlockNode(range, language, code, CodeHighlighter.Tokenize(language, code));
        }

        var shown = new HashSet<MarkdownFrontMatterField>();
        var title = Shown(frontMatter, ["title"], allowList: false, shown)?.Text ?? "";
        var date = Shown(frontMatter, ["date"], allowList: false, shown)?.Text;
        var authors = Shown(frontMatter, s_authorKeys, allowList: true, shown)?.Text;
        var tags = Shown(frontMatter, s_tagKeys, allowList: true, shown)?.Items ?? [];
        var byline = new[] { date, authors }.Where(text => !string.IsNullOrEmpty(text)).Select(text => text!).ToList();
        var fields = frontMatter.Fields
            .Where(field => !shown.Contains(field))
            .Select(field => field.Kind == MarkdownFrontMatterValueKind.Nested
                ? new FrontMatterEntry(field.Key, [], field.Text)
                : new FrontMatterEntry(field.Key, FrontMatterValue(range, field.Text), null))
            .ToList();
        if (title.Length == 0 && byline.Count == 0 && tags.Count == 0 && fields.Count == 0)
        {
            return null;
        }
        return new FrontMatterNode(range, title, byline, tags, fields);
    }

    /// <summary>
    /// The first field of <paramref name="keys"/> that is a single value, or a list when <paramref name="allowList"/>,
    /// which the block shows above its list of fields; <paramref name="shown"/> records it.
    /// </summary>
    private static MarkdownFrontMatterField? Shown(MarkdownFrontMatter frontMatter, string[] keys, bool allowList, HashSet<MarkdownFrontMatterField> shown)
    {
        foreach (var key in keys)
        {
            if (frontMatter.GetField(key) is { } field
                && (field.Kind == MarkdownFrontMatterValueKind.Text || (allowList && field.Kind == MarkdownFrontMatterValueKind.List))
                && field.Text.Length > 0)
            {
                shown.Add(field);
                return field;
            }
        }
        return null;
    }

    /// <summary>
    /// A field's value: its text, or a link when the whole value is an absolute address whose scheme
    /// <see cref="MarkdownOptions.AllowedLinkSchemes"/> allows. A relative address stays text whatever the base URI.
    /// </summary>
    private List<InlineNode> FrontMatterValue(SourceRange range, string text)
    {
        if (text.Length == 0)
        {
            return [];
        }
        var value = new TextNode(range, text);
        if (!text.Any(char.IsWhiteSpace)
            && Uri.TryCreate(text, UriKind.Absolute, out var uri)
            && WritesScheme(text, uri)
            && IsAllowed(uri, _options.AllowedLinkSchemes))
        {
            return [new LinkNode(range, uri, [value])];
        }
        return [value];
    }
}

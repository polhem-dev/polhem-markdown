using Polhem.Markdown.Model;
using Polhem.Markdown.Output;

namespace Polhem.Markdown.Blazor;

internal sealed partial class MarkdownRenderTree
{
    /// <summary>
    /// Writes front matter as <see cref="MarkdownHtml"/> does, with the other fields behind a toggle. The browser keeps
    /// the toggle open or closed as the reader leaves it, since a new render never writes <c>open</c>.
    /// </summary>
    private void FrontMatter(FrontMatterNode frontMatter)
    {
        _builder.OpenElement(0, "div");
        _builder.AddAttribute(1, ClassAttribute, ViewerMarkup.FrontMatterClass);
        _builder.AddAttribute(2, "role", "group");
        if (frontMatter.Title.Length > 0)
        {
            _builder.OpenElement(3, "p");
            _builder.AddAttribute(4, ClassAttribute, ViewerMarkup.FrontMatterTitleClass);
            _builder.AddContent(5, frontMatter.Title);
            _builder.CloseElement();
        }
        if (frontMatter.Byline.Count > 0 || frontMatter.Tags.Count > 0)
        {
            _builder.OpenElement(6, "p");
            _builder.AddAttribute(7, ClassAttribute, ViewerMarkup.FrontMatterBylineClass);
            if (frontMatter.Byline.Count > 0)
            {
                _builder.OpenElement(8, "span");
                _builder.AddContent(9, ViewerMarkup.Byline(frontMatter.Byline));
                _builder.CloseElement();
            }
            foreach (var tag in frontMatter.Tags)
            {
                _builder.OpenElement(10, "span");
                _builder.AddAttribute(11, ClassAttribute, ViewerMarkup.FrontMatterTagClass);
                _builder.AddContent(12, tag);
                _builder.CloseElement();
            }
            _builder.CloseElement();
        }
        if (frontMatter.Fields.Count > 0)
        {
            _builder.OpenElement(13, "details");
            _builder.AddAttribute(14, ClassAttribute, ViewerMarkup.FrontMatterMoreClass);
            _builder.OpenElement(15, "summary");
            _builder.AddContent(16, _viewer.FrontMatterMoreLabel);
            _builder.CloseElement();
            _builder.OpenElement(17, "dl");
            _builder.AddAttribute(18, ClassAttribute, ViewerMarkup.FrontMatterFieldsClass);
            foreach (var field in frontMatter.Fields)
            {
                _builder.OpenRegion(19);
                FrontMatterField(field);
                _builder.CloseRegion();
            }
            _builder.CloseElement();
            _builder.CloseElement();
        }
        _builder.CloseElement();
    }

    private void FrontMatterField(FrontMatterEntry field)
    {
        _builder.OpenElement(0, "dt");
        _builder.AddContent(1, field.Key);
        _builder.CloseElement();
        _builder.OpenElement(2, "dd");
        if (field.Code is { } code)
        {
            _builder.OpenElement(3, "code");
            _builder.AddContent(4, code);
            _builder.CloseElement();
        }
        else
        {
            Inlines(5, field.Value);
        }
        _builder.CloseElement();
    }
}

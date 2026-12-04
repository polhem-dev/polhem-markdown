using Polhem.Markdown.Model;
using static Polhem.Markdown.UnitTests.Model.ModelTestHelpers;

namespace Polhem.Markdown.UnitTests.Model;

/// <summary>Front matter: read, shown, and hidden by default (polhem-dev/polhem-markdown#195).</summary>
public class FrontMatterTests
{
    private static readonly MarkdownOptions s_show = new() { ShowFrontMatter = true };

    private const string Yaml = """
        ---
        title: "Hello, world"
        date: 2024-05-01
        author: Jane Doe
        tags:
          - dotnet
          - "markdown"
        draft: false
        homepage: https://example.com/post
        params:
          color: red
          size: 2
        ---
        # Body

        Text.
        """;

    private const string Toml = """
        +++
        title = 'Hugo post'
        date = 2024-05-01T10:00:00+08:00
        authors = ["Jane", "John"]
        categories = [
          "web",  # a comment
          "go",
        ]
        weight = 10

        [params]
        color = "red"
        +++
        Text.
        """;

    [Fact(DisplayName = "YAML front matter: keys in order, quoted and plain values, block lists and nested maps")]
    public void Read_Yaml()
    {
        var frontMatter = MarkdownFrontMatter.Read(Yaml);

        Assert.Equal(MarkdownFrontMatterFormat.Yaml, frontMatter.Format);
        Assert.Equal(["title", "date", "author", "tags", "draft", "homepage", "params"], frontMatter.Fields.Select(field => field.Key));
        Assert.Equal("Hello, world", frontMatter.Title);
        Assert.Equal("2024-05-01", frontMatter.GetField("DATE")!.Text);
        var tags = frontMatter.GetField("tags")!;
        Assert.Equal(MarkdownFrontMatterValueKind.List, tags.Kind);
        Assert.Equal(["dotnet", "markdown"], tags.Items);
        Assert.Equal("dotnet, markdown", tags.Text);
        var nested = frontMatter.GetField("params")!;
        Assert.Equal(MarkdownFrontMatterValueKind.Nested, nested.Kind);
        Assert.Equal("color: red\nsize: 2", nested.Text);
        Assert.Empty(nested.Items);
    }

    [Theory(DisplayName = "YAML values: quotes, escapes, comments, flow lists and block scalars")]
    [InlineData("a: 'it''s'", "it's")]
    [InlineData("a: \"tab\\tand \\u00e9\"", "tab\tand é")]
    [InlineData("a: plain # a comment", "plain")]
    [InlineData("a: \"# not a comment\"", "# not a comment")]
    [InlineData("a: C# and F#", "C# and F#")]
    [InlineData("a: |\n  one\n  two\n", "one\ntwo")]
    [InlineData("a: >-\n  one\n  two\n\n  three", "one two\nthree")]
    [InlineData("a: a long\n  plain value", "a long plain value")]
    [InlineData("\"quoted key\": x", "x")]
    [InlineData("a:", "")]
    public void Read_YamlValues(string yaml, string expected)
    {
        var field = Assert.Single(MarkdownFrontMatter.Read("---\n" + yaml + "\n---\n").Fields);

        Assert.Equal(MarkdownFrontMatterValueKind.Text, field.Kind);
        Assert.Equal(expected, field.Text);
    }

    [Fact(DisplayName = "YAML flow lists split at top-level commas, and a list of maps is nested")]
    public void Read_YamlLists()
    {
        var frontMatter = MarkdownFrontMatter.Read("---\ntags: [a, 'b, c', \"d\", don't]\nlist:\n- x\n- y\nauthors:\n  - name: A\n    url: u\n---\n");

        Assert.Equal(["a", "b, c", "d", "don't"], frontMatter.GetField("tags")!.Items);
        Assert.Equal(["x", "y"], frontMatter.GetField("list")!.Items);
        Assert.Equal(MarkdownFrontMatterValueKind.Nested, frontMatter.GetField("authors")!.Kind);
        Assert.Equal("- name: A\n  url: u", frontMatter.GetField("authors")!.Text);
    }

    [Fact(DisplayName = "TOML front matter: strings, dates, numbers, arrays over several lines and tables")]
    public void Read_Toml()
    {
        var frontMatter = MarkdownFrontMatter.Read(Toml);

        Assert.Equal(MarkdownFrontMatterFormat.Toml, frontMatter.Format);
        Assert.Equal(["title", "date", "authors", "categories", "weight", "params"], frontMatter.Fields.Select(field => field.Key));
        Assert.Equal("Hugo post", frontMatter.Title);
        Assert.Equal("2024-05-01T10:00:00+08:00", frontMatter.GetField("date")!.Text);
        Assert.Equal(["Jane", "John"], frontMatter.GetField("authors")!.Items);
        Assert.Equal(["web", "go"], frontMatter.GetField("categories")!.Items);
        Assert.Equal("10", frontMatter.GetField("weight")!.Text);
        Assert.Equal(MarkdownFrontMatterValueKind.Nested, frontMatter.GetField("params")!.Kind);
        Assert.Equal("color = \"red\"", frontMatter.GetField("params")!.Text);
    }

    [Theory(DisplayName = "TOML values: escapes, literal and multi-line strings, dotted keys and inline tables")]
    [InlineData("a = \"line\\nbreak \\u00e9\"", "a", "line\nbreak é")]
    [InlineData("a = 'C:\\path'", "a", "C:\\path")]
    [InlineData("a = \"\"\"\none\ntwo\"\"\"", "a", "one\ntwo")]
    [InlineData("a = '''\nraw \\n'''", "a", "raw \\n")]
    [InlineData("site.name = \"x\"", "site.name", "x")]
    [InlineData("a = true # yes", "a", "true")]
    [InlineData("a = { b = 1 }", "a", "{ b = 1 }")]
    public void Read_TomlValues(string toml, string key, string expected)
    {
        var field = Assert.Single(MarkdownFrontMatter.Read("+++\n" + toml + "\n+++\n").Fields);

        Assert.Equal(key, field.Key);
        Assert.Equal(expected, field.Text);
    }

    [Theory(DisplayName = "Front matter that cannot be read has its format and no fields")]
    [InlineData("---\njust a line\n---\n", MarkdownFrontMatterFormat.Yaml)]
    [InlineData("---\na: 1\na: 2\n---\n", MarkdownFrontMatterFormat.Yaml)]
    [InlineData("---\na: \"unclosed\n---\n", MarkdownFrontMatterFormat.Yaml)]
    [InlineData("---\na: [1, 2\n---\n", MarkdownFrontMatterFormat.Yaml)]
    [InlineData("---\n  indented: x\n---\n", MarkdownFrontMatterFormat.Yaml)]
    [InlineData("+++\ntitle: x\n+++\n", MarkdownFrontMatterFormat.Toml)]
    [InlineData("+++\na = bare words\n+++\n", MarkdownFrontMatterFormat.Toml)]
    [InlineData("+++\na = \"x\" trailing\n+++\n", MarkdownFrontMatterFormat.Toml)]
    [InlineData("+++\na = 1\na = 2\n+++\n", MarkdownFrontMatterFormat.Toml)]
    public void Read_Malformed_HasNoFields(string markdown, MarkdownFrontMatterFormat format)
    {
        var frontMatter = MarkdownFrontMatter.Read(markdown);

        Assert.Equal(format, frontMatter.Format);
        Assert.Empty(frontMatter.Fields);
        Assert.Null(frontMatter.Title);
    }

    [Fact(DisplayName = "Reading any beginning of the samples never throws")]
    public void Read_EveryPrefix_DoesNotThrow()
    {
        foreach (var sample in new[] { Yaml, Toml })
        {
            for (var length = 0; length <= sample.Length; length++)
            {
                var text = sample[..length];
                var exception = Record.Exception(() =>
                {
                    _ = MarkdownFrontMatter.Read(text);
                    _ = Parse(text, s_show);
                    _ = Parse(sample[..3] + "\n" + sample[length..] + "\n" + sample[..3] + "\n", s_show);
                });
                Assert.Null(exception);
            }
        }
    }

    [Theory(DisplayName = "A text without front matter at its first line has none")]
    [InlineData("# Title\n\n---\ntitle: x\n---")]
    [InlineData("Text.\n\n+++\na = 1\n+++")]
    [InlineData("+++\na = 1")]
    [InlineData("")]
    public void Read_NoFrontMatter(string markdown)
    {
        var frontMatter = MarkdownFrontMatter.Read(markdown);

        Assert.Equal(MarkdownFrontMatterFormat.None, frontMatter.Format);
        Assert.Empty(frontMatter.Fields);
    }

    [Fact(DisplayName = "TOML front matter is hidden by default, where it used to show as a paragraph")]
    public void Build_Toml_HiddenByDefault()
    {
        var document = Parse(Toml);

        Assert.Equal("Text.", Text(Single<ParagraphNode>(document).Inlines));
    }

    [Fact(DisplayName = "An unclosed +++ line is text, as before")]
    public void Build_UnclosedToml_IsText()
    {
        Assert.Equal("+++ a = 1", Text(Single<ParagraphNode>(Parse("+++\na = 1")).Inlines));
    }

    [Fact(DisplayName = "Shown, front matter is one block at the top: title, byline, tags and the other fields")]
    public void Build_Shown_OneBlock()
    {
        var document = Parse(Yaml, s_show);

        var frontMatter = Assert.IsType<FrontMatterNode>(document.Blocks[0]);
        Assert.Equal("Hello, world", frontMatter.Title);
        Assert.Equal(["2024-05-01", "Jane Doe"], frontMatter.Byline);
        Assert.Equal(["dotnet", "markdown"], frontMatter.Tags);
        Assert.Equal(["draft", "homepage", "params"], frontMatter.Fields.Select(field => field.Key));
        Assert.Equal("false", Text(frontMatter.Fields[0].Value));
        var link = Assert.IsType<LinkNode>(Assert.Single(frontMatter.Fields[1].Value));
        Assert.Equal(new Uri("https://example.com/post"), link.Target);
        Assert.Equal("color: red\nsize: 2", frontMatter.Fields[2].Code);
        Assert.IsType<HeadingNode>(document.Blocks[1]);
    }

    [Fact(DisplayName = "TOML front matter shows the same block, with authors and categories in the byline and tags")]
    public void Build_Toml_Shown()
    {
        var frontMatter = Assert.IsType<FrontMatterNode>(Parse(Toml, s_show).Blocks[0]);

        Assert.Equal("Hugo post", frontMatter.Title);
        Assert.Equal(["2024-05-01T10:00:00+08:00", "Jane, John"], frontMatter.Byline);
        Assert.Equal(["web", "go"], frontMatter.Tags);
        Assert.Equal(["weight", "params"], frontMatter.Fields.Select(field => field.Key));
    }

    [Fact(DisplayName = "The title is not a heading: not listed, given no id, and does not change the ids of headings")]
    public void Build_Title_IsNotAHeading()
    {
        var document = Parse("---\ntitle: Body\n---\n# Body", s_show);

        var heading = Assert.Single(document.Headings);
        Assert.Equal("body", heading.Id);
        Assert.DoesNotContain(AllNodes(document), node => node is HeadingNode { Id: "body-1" });
    }

    [Theory(DisplayName = "A value is a link only when it is an absolute address with an allowed scheme")]
    [InlineData("javascript:alert(1)")]
    [InlineData("docs/setup.md")]
    [InlineData("https://example.com/a b")]
    [InlineData("ftp://example.com/")]
    public void Build_Value_LinkOnlyWhenAllowed(string value)
    {
        var options = new MarkdownOptions { ShowFrontMatter = true, BaseUri = new Uri("https://example.com/") };

        var frontMatter = Assert.IsType<FrontMatterNode>(Parse("---\nurl: \"" + value + "\"\n---\n", options).Blocks[0]);

        Assert.Equal(value, Assert.IsType<TextNode>(Assert.Single(frontMatter.Fields[0].Value)).Text);
    }

    [Fact(DisplayName = "Markdown in a value is text")]
    public void Build_Value_MarkdownIsText()
    {
        var frontMatter = Assert.IsType<FrontMatterNode>(Parse("---\ntitle: \"**bold** <b>x</b>\"\nsummary: \"[a](https://e.com)\"\n---\n", s_show).Blocks[0]);

        Assert.Equal("**bold** <b>x</b>", frontMatter.Title);
        Assert.Equal("[a](https://e.com)", Assert.IsType<TextNode>(Assert.Single(frontMatter.Fields[0].Value)).Text);
    }

    [Theory(DisplayName = "Shown front matter that cannot be read is a code block of its source")]
    [InlineData("---\njust a line\n---\nText.", "yaml", "just a line")]
    [InlineData("+++\nnot toml\n+++\nText.", "toml", "not toml")]
    public void Build_Malformed_IsCode(string markdown, string language, string code)
    {
        var document = Parse(markdown, s_show);

        var block = Assert.IsType<CodeBlockNode>(document.Blocks[0]);
        Assert.Equal(language, block.Language);
        Assert.Equal(code, block.Code);
        Assert.IsType<ParagraphNode>(document.Blocks[1]);
    }

    [Fact(DisplayName = "Empty front matter shows nothing")]
    public void Build_Empty_ShowsNothing()
    {
        Assert.IsType<ParagraphNode>(Assert.Single(Parse("---\n# only a comment\n---\nText.", s_show).Blocks));
    }

    [Fact(DisplayName = "The option off keeps the model exactly as without front matter")]
    public void Build_OptionOff_SameAsWithout()
    {
        var with = Parse(Yaml);
        var without = Parse(Yaml[(Yaml.IndexOf("# Body", StringComparison.Ordinal))..]);

        Assert.Equal(
            without.Blocks.Select(block => block.GetType().Name + ":" + string.Join("|", AllNodes(new DocumentNode([block])).OfType<TextNode>().Select(text => text.Text))),
            with.Blocks.Select(block => block.GetType().Name + ":" + string.Join("|", AllNodes(new DocumentNode([block])).OfType<TextNode>().Select(text => text.Text))));
    }
}

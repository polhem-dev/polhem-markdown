using Polhem.Markdown;
using Polhem.Markdown.Editing;
using Polhem.Markdown.Model;

// Parses a text with every kind of node the model has and checks that each one came out.
const string Markdown = """
    ---
    title: Front matter, shown with ShowFrontMatter
    tags: [aot, smoke]
    homepage: https://example.com/
    ---
    # Heading :tada:

    A paragraph with *italic*, **bold**, `code`, a [link](https://example.com/), <https://example.org/>, [next](#next), a note[^n],
    a hard break\
    and <b>raw HTML</b> &amp; ![an image](https://example.com/i.png).

    1. one
    2. two
       - nested
       - [x] a done task, ~~struck~~

    ## Next

    > quoted

    > [!TIP]
    > An alert.

    ```csharp
    var x = 1; // one
    ```

    ```mermaid
    flowchart LR
        A([Start]) -- go --> B{Done?}
        B -.->|no| C[[Retry]]
    ```

    ```mermaid
    flowchart TD
        A[unclosed --> B
    ```

    ```mermaid
    sequenceDiagram
        participant U as User
        U->>S: request
        Note over U,S: a note
        S-->>U: response
    ```

    ```mermaid
    classDiagram
        Animal <|-- Duck
        Animal : +int age
    ```

    ```mermaid
    gantt
        dateFormat YYYY-MM-DD
        section Build
        Parser :a1, 2026-12-07, 10d
    ```

    <p align="center"><img src="https://example.com/logo.png" width="100"></p>

    <details><summary>More</summary>Hidden</details>

    Math $\frac{a}{b}$ and

    $$
    \sqrt{x^2}
    $$

    | a | b |
    |:--|--:|
    | 1 | 2 |

    ---

    [^n]: The note.
    """;

var document = MarkdownModelBuilder.Build(Markdown, new MarkdownOptions { ShowFrontMatter = true });

var found = new HashSet<Type>();
foreach (var block in document.Blocks)
{
    Collect(block);
}

Type[] expected =
[
    typeof(HeadingNode), typeof(ParagraphNode), typeof(ListNode), typeof(ListItemNode), typeof(QuoteNode), typeof(AlertNode),
    typeof(CodeBlockNode), typeof(DiagramNode), typeof(TableNode), typeof(TableRowNode), typeof(TableCellNode), typeof(ThematicBreakNode),
    typeof(TextNode), typeof(EmphasisNode), typeof(CodeSpanNode), typeof(LinkNode), typeof(AnchorLinkNode), typeof(ImageNode), typeof(LineBreakNode),
    typeof(FootnotesNode), typeof(FootnoteNode), typeof(FootnoteReferenceNode), typeof(FootnoteBackLinkNode),
    typeof(AlignedBlockNode), typeof(DetailsNode), typeof(MathNode), typeof(MathBlockNode), typeof(FrontMatterNode),
];
var missing = expected.Where(type => !found.Contains(type)).Select(type => type.Name).ToList();
if (missing.Count > 0)
{
    await Console.Error.WriteLineAsync("Missing nodes: " + string.Join(", ", missing));
    return 1;
}

// Mermaider draws the diagrams, which exercises its parsers and layout under trimming; the one with a syntax error
// stays code.
var diagrams = document.Blocks.OfType<DiagramNode>().ToList();
if (diagrams.Count != 4 || diagrams.Any(diagram => !diagram.Svg.Markup.StartsWith("<svg", StringComparison.Ordinal) || diagram.Svg.Width <= 0))
{
    await Console.Error.WriteLineAsync($"Expected four drawn diagrams, found {diagrams.Count}.");
    return 1;
}

// The C# block is highlighted, which exercises the scanners under trimming.
if (document.Blocks.OfType<CodeBlockNode>().First(block => block.Language == "csharp").Tokens.Count == 0)
{
    await Console.Error.WriteLineAsync("Expected the C# code block to be highlighted.");
    return 1;
}

// The editor's syntax colouring reads the same text: every kind of span it colours must come out.
var kinds = MarkdownSyntaxScanner.Scan(Markdown).Select(span => span.Kind).ToHashSet();
var missingKinds = Enum.GetValues<MarkdownSyntaxKind>().Where(kind => kind != MarkdownSyntaxKind.None && !kinds.Contains(kind)).ToList();
if (missingKinds.Count > 0)
{
    await Console.Error.WriteLineAsync("Missing syntax kinds: " + string.Join(", ", missingKinds));
    return 1;
}

// The HTML export writes the same text from the model, with the viewer's stylesheet, which is an embedded resource the
// trimmer must keep, and an image embedded through the host's callback.
var page = MarkdownHtml.ToPage(Markdown, new MarkdownOptions { ShowFrontMatter = true }, new MarkdownHtmlOptions
{
    ImageContent = _ => new MarkdownImageContent("image/png", new byte[] { 1, 2, 3 }),
});
string[] expectedMarkup =
[
    "<!DOCTYPE html>", ".pmd .pmd-alert-note {", "<h1 id=\"heading", "<span class=\"pmd-tk-keyword\">var</span>",
    "<div class=\"pmd-diagram\"><svg", "<math", "<title>Front matter, shown with ShowFrontMatter</title>", "<dl class=\"pmd-front-matter-fields\">", "src=\"data:image/png;base64,AQID\"", "<section class=\"pmd-footnotes\">",
];
var missingMarkup = expectedMarkup.Where(markup => !page.Contains(markup, StringComparison.Ordinal)).ToList();
if (missingMarkup.Count > 0 || page.Contains("<script", StringComparison.OrdinalIgnoreCase))
{
    await Console.Error.WriteLineAsync("Unexpected HTML; missing: " + string.Join(", ", missingMarkup));
    return 1;
}

await Console.Out.WriteLineAsync($"Polhem.Markdown AOT smoke test passed ({found.Count} node types).");
return 0;

void Collect(MarkdownNode node)
{
    found.Add(node.GetType());
    IEnumerable<MarkdownNode> children = node switch
    {
        ParagraphNode paragraph => paragraph.Inlines,
        HeadingNode heading => heading.Inlines,
        ListNode list => list.Items,
        ListItemNode item => item.Blocks,
        QuoteNode quote => quote.Blocks,
        AlertNode alert => alert.Blocks,
        AlignedBlockNode aligned => aligned.Blocks,
        DetailsNode details => details.Summary.Concat<MarkdownNode>(details.Blocks),
        FrontMatterNode frontMatter => frontMatter.Fields.SelectMany(field => field.Value),
        TableNode table => table.HeaderRows.Concat(table.Rows),
        TableRowNode row => row.Cells,
        TableCellNode cell => cell.Inlines,
        EmphasisNode emphasis => emphasis.Inlines,
        LinkNode link => link.Inlines,
        AnchorLinkNode anchor => anchor.Inlines,
        FootnotesNode footnotes => footnotes.Notes,
        FootnoteNode note => note.Blocks,
        _ => [],
    };
    foreach (var child in children)
    {
        Collect(child);
    }
}

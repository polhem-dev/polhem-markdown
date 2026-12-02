using Polhem.Markdown.Diagrams;
using Polhem.Markdown.Model;
using static Polhem.Markdown.UnitTests.Model.ModelTestHelpers;

namespace Polhem.Markdown.UnitTests.Diagrams;

public class MermaidBlockTests
{
    private static string Fence(string code, string language = "mermaid") => "```" + language + "\n" + code + "\n```";

    [Theory(DisplayName = "A mermaid block becomes a diagram, whatever the case of the language")]
    [InlineData("mermaid")]
    [InlineData("Mermaid")]
    public void Build_Diagram_BecomesDiagram(string language)
    {
        var markdown = Fence("flowchart TD\n  A --> B", language);

        var diagram = Single<DiagramNode>(Parse(markdown));

        Assert.Equal(new SourceRange(0, markdown.Length), diagram.Range);
        Assert.StartsWith("<svg", diagram.Svg.Markup, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "With diagrams turned off a mermaid block stays code")]
    public void Build_DiagramsOff_StaysCode()
    {
        var code = Single<CodeBlockNode>(Parse(Fence("flowchart TD\n  A --> B"), new MarkdownOptions { RenderMermaidDiagrams = false }));

        Assert.Equal("mermaid", code.Language);
    }

    [Theory(DisplayName = "A diagram Mermaider cannot draw stays code, unchanged")]
    [InlineData("")]
    [InlineData("info")]
    [InlineData("fooDiagram\n  A --> B")]
    [InlineData("flowchart TD\n  A[unclosed --> B")]
    [InlineData("flowchart TD\n  A --> B\n  click A callback \"tip\"")]
    [InlineData("sequenceDiagram\n  A->>B: hi\n  loop every minute\n    B->>A: tick")]
    [InlineData("classDiagram\n  class A {")]
    // Mermaider 0.19.0 does not read circle and cross edge ends yet.
    [InlineData("flowchart TD\n  A --o B")]
    public void Build_Undrawable_StaysCode(string diagram)
    {
        var code = Single<CodeBlockNode>(Parse(Fence(diagram)));

        Assert.Equal("mermaid", code.Language);
        Assert.Equal(diagram, code.Code);
    }

    [Theory(DisplayName = "Syntax outside the subset the viewers drew before is drawn now")]
    [InlineData("flowchart TD\n  subgraph one\n    A --> B\n  end")]
    [InlineData("flowchart TD\n  A --> B\n  classDef red fill:#f00\n  class A red")]
    [InlineData("flowchart TD\n  A --> B\n  style A fill:#f00")]
    [InlineData("flowchart TD\n  A & B --> C")]
    [InlineData("flowchart TD\n  A[(Database)] --> B>Flag] <--> C")]
    [InlineData("sequenceDiagram\n  autonumber\n  A->>+B: hi\n  loop every minute\n    B->>A: tick\n  end")]
    [InlineData("---\ntitle: x\n---\nflowchart TD\n  A --> B")]
    [InlineData("%% before\nflowchart TD\n  %% inside\n  A --> B")]
    public void Build_WiderSyntax_IsDrawn(string diagram)
    {
        Single<DiagramNode>(Parse(Fence(diagram)));
    }

    [Fact(DisplayName = "A diagram longer than the limit stays code")]
    public void Build_TooLong_StaysCode()
    {
        var nodes = string.Join("\n", Enumerable.Range(0, MermaidDiagram.MaxCodeLength / 8).Select(index => "  N" + index + " --> M"));

        Single<CodeBlockNode>(Parse(Fence("flowchart TD\n" + nodes)));
    }

    [Fact(DisplayName = "Any other fenced block is not affected")]
    public void Build_OtherLanguage_StaysCode()
    {
        Assert.Equal("text", Single<CodeBlockNode>(Parse(Fence("flowchart TD\n  A --> B", "text"))).Language);
    }
}

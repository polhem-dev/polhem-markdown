using Markdig;
using Markdig.Renderers;

namespace Polhem.Markdown.FrontMatter;

/// <summary>
/// Adds <see cref="TomlFrontMatterParser"/> first, before the parsers of lists and paragraphs, which would otherwise read
/// the opening <c>+++</c> line as text.
/// </summary>
internal sealed class TomlFrontMatterExtension : IMarkdownExtension
{
    public void Setup(MarkdownPipelineBuilder pipeline)
    {
        if (!pipeline.BlockParsers.Contains<TomlFrontMatterParser>())
        {
            pipeline.BlockParsers.Insert(0, new TomlFrontMatterParser());
        }
    }

    public void Setup(MarkdownPipeline pipeline, IMarkdownRenderer renderer)
    {
        // Nothing is rendered by Markdig; the model builder reads the syntax tree.
    }
}

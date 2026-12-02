using Polhem.Markdown.Diagrams;

namespace Polhem.Markdown.Model;

/// <summary>
/// A <c>mermaid</c> code block that was drawn as SVG. A block that cannot be drawn stays a <see cref="CodeBlockNode"/>.
/// </summary>
internal sealed record DiagramNode(SourceRange Range, DiagramSvg Svg) : BlockNode(Range);

using Markdig.Parsers;
using Markdig.Syntax;

namespace Polhem.Markdown.FrontMatter;

/// <summary>
/// Front matter between <c>+++</c> lines at the very top of a text, Hugo's TOML form. Its lines are the TOML between the
/// fences. Markdig reads the YAML form (<c>---</c>) into its own block; this is the same for TOML.
/// </summary>
internal sealed class TomlFrontMatterBlock(BlockParser parser) : CodeBlock(parser);

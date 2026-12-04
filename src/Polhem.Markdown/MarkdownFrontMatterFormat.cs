namespace Polhem.Markdown;

/// <summary>The form of a text's front matter.</summary>
public enum MarkdownFrontMatterFormat
{
    /// <summary>The text has no front matter.</summary>
    None,

    /// <summary>YAML between <c>---</c> lines, as Jekyll, Hugo, Docusaurus and others write it.</summary>
    Yaml,

    /// <summary>TOML between <c>+++</c> lines, as Hugo writes it.</summary>
    Toml,
}

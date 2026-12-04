using Polhem.Markdown.Formulas;
using Polhem.Markdown.Model;

namespace Polhem.Markdown.Tests.Shared;

/// <summary>
/// The node types of the model, found by reflection, and a text that contains every one of them. Each viewer's node
/// coverage test renders the text and compares the types it drew with <see cref="All"/>, so a node type added to the
/// model fails the tests of every viewer that does not draw it. The math in the text likewise contains every
/// <see cref="Formulas"/> type.
/// </summary>
internal static class ModelNodeTypes
{
    public static IReadOnlySet<Type> All { get; } = typeof(MarkdownNode).Assembly.GetTypes()
        .Where(type => type.IsSubclassOf(typeof(MarkdownNode)) && !type.IsAbstract)
        .ToHashSet();

    /// <summary>The part types a formula is made of.</summary>
    public static IReadOnlySet<Type> Formulas { get; } = typeof(IFormulaItem).Assembly.GetTypes()
        .Where(type => typeof(IFormulaItem).IsAssignableFrom(type) && !type.IsInterface && !type.IsAbstract)
        .ToHashSet();

    /// <summary>
    /// The options that show every node type of AllNodes.md, front matter included, which is hidden by default.
    /// </summary>
    public static MarkdownOptions AllNodesOptions() => new() { ShowFrontMatter = true };

    /// <summary>The contents of AllNodes.md, which is copied next to each test assembly.</summary>
    public static string AllNodesMarkdown() => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "AllNodes.md"));
}

namespace Polhem.Markdown.UnitTests;

/// <summary>
/// The packages under src, with the assemblies each one may reference besides .NET, and what the external packages they
/// take bring with them.
/// <see cref="DependencyGateTests.PackageList_ProjectsUnderSrc_AllListed"/> fails when a package under src is missing
/// here, so every gate that reads this list covers a new package too.
/// </summary>
internal static class Packages
{
    public static readonly IReadOnlyDictionary<string, string[]> AllowedReferences = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["Polhem.Markdown"] = ["Markdig", "Mermaider"],
        ["Polhem.Markdown.Avalonia"] = ["Polhem.Markdown", "Avalonia", "AvaloniaEdit", "Svg", "SkiaSharp"],
        ["Polhem.Markdown.Blazor"] = ["Polhem.Markdown", "Microsoft.AspNetCore.Components", "Microsoft.JSInterop"],
    };

    public static TheoryData<string> Names => [.. AllowedReferences.Keys];

    /// <summary>
    /// The external assemblies the core package ships with, with the assemblies each one may reference besides .NET.
    /// Every one of them reaches every consumer, so an upgrade that brings a new one fails
    /// <see cref="DependencyGateTests.ReferencedAssemblies_EachExternalAssembly_AreAllowed"/>.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string[]> ExternalReferences = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["Markdig"] = [],
        ["Mermaider"] = ["Sugiyama", "Microsoft.Extensions.ObjectPool"],
        ["Sugiyama"] = [],
    };

    public static TheoryData<string> ExternalNames => [.. ExternalReferences.Keys];
}

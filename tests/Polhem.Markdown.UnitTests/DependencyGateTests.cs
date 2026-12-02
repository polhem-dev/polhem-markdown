using System.Reflection;

namespace Polhem.Markdown.UnitTests;

/// <summary>
/// Each package references only .NET, the other packages of this repository and its own external package. The
/// build-time gate in src/Directory.Build.targets checks the package references; these tests check the assemblies each
/// package actually references, that every package under src is listed in <see cref="Packages"/>, and what the external
/// assemblies the core package ships with reference in turn.
/// </summary>
public class DependencyGateTests
{
    private static readonly string[] s_dotNet = ["System", "netstandard", "Microsoft.Extensions"];

    [Fact(DisplayName = "Every package under src is listed, so a new package cannot go unchecked")]
    public void PackageList_ProjectsUnderSrc_AllListed()
    {
        var projects = Directory.GetFiles(RepositoryPaths.SourceDirectory(), "*.csproj", SearchOption.AllDirectories)
            .Select(Path.GetFileNameWithoutExtension)
            .Order(StringComparer.Ordinal);

        Assert.Equal(Packages.AllowedReferences.Keys.Order(StringComparer.Ordinal), projects);
    }

    [Theory(DisplayName = "Each package's assembly references only .NET and the assemblies allowed for it")]
    [MemberData(nameof(Packages.Names), MemberType = typeof(Packages))]
    public void ReferencedAssemblies_EachPackage_AreAllowed(string package)
    {
        Assert.Empty(Unexpected(package, Packages.AllowedReferences[package]));
    }

    [Theory(DisplayName = "Each external assembly the core package ships with references only .NET and the assemblies listed for it")]
    [MemberData(nameof(Packages.ExternalNames), MemberType = typeof(Packages))]
    public void ReferencedAssemblies_EachExternalAssembly_AreAllowed(string assembly)
    {
        Assert.Empty(Unexpected(assembly, Packages.ExternalReferences[assembly]));
    }

    private static List<string> Unexpected(string assembly, string[] allowedReferences)
    {
        var allowed = allowedReferences.Concat(s_dotNet).ToArray();
        return Assembly.Load(assembly).GetReferencedAssemblies()
            .Select(reference => reference.Name!)
            .Where(name => !allowed.Any(prefix => name == prefix || name.StartsWith(prefix + ".", StringComparison.Ordinal)))
            .ToList();
    }
}

using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace Polhem.Markdown.Avalonia.UnitTests;

/// <summary>What keeps the editor's templates in an app that is trimmed (polhem-dev/polhem-markdown#200).</summary>
public class EditorThemeTests
{
    [Fact(DisplayName = "The loader the editor theme keeps from trimming exists in AvaloniaEdit")]
    public void DynamicDependency_NamesTheLoaderAvaloniaUses()
    {
        var constructor = typeof(EditorTheme).GetConstructor(Type.EmptyTypes)!;
        var dependency = Assert.Single(constructor.GetCustomAttributes<DynamicDependencyAttribute>());

        var assembly = Assembly.Load(dependency.AssemblyName!);
        var loader = assembly.GetType(dependency.TypeName!);

        Assert.NotNull(loader);
        Assert.Contains(loader.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static),
            method => method.Name == dependency.MemberSignature);
    }
}

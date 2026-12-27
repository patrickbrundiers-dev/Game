using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml.Linq;

namespace WorldDominion.Architecture.Tests;

/// <summary>Guards the module boundaries that docs/architecture.md describes.</summary>
public class ModuleBoundaryTests
{
    private const string Prefix = "WorldDominion.";

    /// <summary>The allowed project references. Changing this table is an architecture decision (see docs/adr).</summary>
    public static TheoryData<string, string[]> AllowedReferences => new()
    {
        { "Contracts", [] },
        { "Simulation", ["Contracts"] },
        { "Application", ["Contracts", "Simulation"] },
        { "Infrastructure", ["Application", "Contracts"] },
        { "MapTools", ["Application", "Contracts", "Infrastructure"] },
        { "Client", ["Application", "Contracts", "Infrastructure"] },
    };

    [Theory]
    [MemberData(nameof(AllowedReferences))]
    public void Projects_reference_only_allowed_modules(string module, string[] allowed)
    {
        var references = LoadProject(module).Descendants("ProjectReference")
            .Select(reference => reference.Attribute("Include")!.Value.Split('\\', '/')[^1])
            .Select(file => file[Prefix.Length..^".csproj".Length]);

        Assert.Empty(references.Except(allowed));
    }

    [Fact]
    public void Every_source_project_has_a_boundary_rule()
    {
        var projects = Directory.GetDirectories(SourceDirectory()).Select(path => Path.GetFileName(path)[Prefix.Length..]);

        Assert.Equal(AllowedReferences.Select(row => row.Data.Item1).Order(), projects.Order());
    }

    [Theory]
    [InlineData("Contracts")]
    [InlineData("Simulation")]
    public void Core_depends_only_on_the_base_class_library(string module)
    {
        var references = Assembly.Load(Prefix + module).GetReferencedAssemblies().Select(name => name.Name!);

        Assert.All(references, name => Assert.True(
            name.StartsWith("System.", StringComparison.Ordinal) || name == "WorldDominion.Contracts",
            $"{module} must not depend on {name}."));
    }

    [Theory]
    [InlineData("Contracts")]
    [InlineData("Simulation")]
    [InlineData("Application")]
    [InlineData("Infrastructure")]
    [InlineData("MapTools")]
    public void Only_the_client_uses_Godot(string module)
    {
        var references = Assembly.Load(Prefix + module).GetReferencedAssemblies().Select(name => name.Name!);

        Assert.DoesNotContain(references, name => name.Contains("Godot", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain("Godot", LoadProject(module).ToString(), StringComparison.OrdinalIgnoreCase);
    }

    private static XDocument LoadProject(string module) => XDocument.Load(
        Path.Combine(SourceDirectory(), Prefix + module, $"{Prefix}{module}.csproj"));

    private static string SourceDirectory([CallerFilePath] string thisFile = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(thisFile)!, "..", "..", "src"));
}

using Shouldly;

namespace Architecture.Tests;

/// <summary>Rules on project references. These hold for every current and future module.</summary>
public sealed class ProjectDependencyTests
{
    private static readonly ProjectGraph Graph = ProjectGraph.Load();

    [Fact]
    public void ProjectGraph_HasNoCycles()
    {
        foreach (var project in Graph.References.Keys)
        {
            Graph.TransitiveReferences(project).ShouldNotContain(project, $"{project} participates in a reference cycle");
        }
    }

    [Fact]
    public void Modules_ReferenceOtherModules_OnlyThroughContracts()
    {
        var violations = new List<string>();
        foreach (var (project, references) in Graph.References)
        {
            if (ProjectGraph.ParseModuleProject(project) is not { } source)
            {
                continue;
            }

            foreach (var reference in references)
            {
                if (ProjectGraph.ParseModuleProject(reference) is { } target && target.Module != source.Module && target.Layer != "Contracts")
                {
                    violations.Add($"{project} -> {reference}");
                }
            }
        }

        violations.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("Banking.BuildingBlocks.")]
    [InlineData("Banking.Platform.")]
    public void SharedCode_NeverReferencesModules(string prefix)
    {
        var violations = Graph.References
            .Where(p => p.Key.StartsWith(prefix, StringComparison.Ordinal))
            .SelectMany(p => Graph.TransitiveReferences(p.Key).Where(r => r.StartsWith("Banking.Modules.", StringComparison.Ordinal)).Select(r => $"{p.Key} -> {r}"))
            .ToList();

        violations.ShouldBeEmpty();
    }

    [Fact]
    public void BuildingBlocks_NeverReferencePlatform()
    {
        var violations = Graph.References
            .Where(p => p.Key.StartsWith("Banking.BuildingBlocks.", StringComparison.Ordinal))
            .SelectMany(p => Graph.TransitiveReferences(p.Key).Where(r => r.StartsWith("Banking.Platform.", StringComparison.Ordinal)).Select(r => $"{p.Key} -> {r}"))
            .ToList();

        violations.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("Domain", new[] { "Application", "Infrastructure", "Presentation", "Contracts" })]
    [InlineData("Application", new[] { "Infrastructure", "Presentation" })]
    [InlineData("Presentation", new[] { "Infrastructure" })]
    [InlineData("Contracts", new[] { "Domain", "Application", "Infrastructure", "Presentation" })]
    public void ModuleLayers_PointInward(string layer, string[] forbiddenLayers)
    {
        var violations = Graph.References.Keys
            .Where(p => ProjectGraph.ParseModuleProject(p)?.Layer == layer)
            .SelectMany(p => Graph.TransitiveReferences(p).Where(r => ProjectGraph.ParseModuleProject(r) is { } t && forbiddenLayers.Contains(t.Layer)).Select(r => $"{p} -> {r}"))
            .ToList();

        violations.ShouldBeEmpty();
    }

    [Fact]
    public void ModuleDomainAndContracts_DoNotReferencePlatform()
    {
        var violations = Graph.References.Keys
            .Where(p => ProjectGraph.ParseModuleProject(p)?.Layer is "Domain" or "Contracts" or "Application")
            .SelectMany(p => Graph.TransitiveReferences(p).Where(r => r.StartsWith("Banking.Platform.", StringComparison.Ordinal) || r == "Banking.BuildingBlocks.Infrastructure").Select(r => $"{p} -> {r}"))
            .ToList();

        violations.ShouldBeEmpty();
    }
}

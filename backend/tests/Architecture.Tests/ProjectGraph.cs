using System.Xml.Linq;

namespace Architecture.Tests;

/// <summary>Project-reference graph read from the .csproj files under /src.</summary>
internal sealed class ProjectGraph
{
    private ProjectGraph(Dictionary<string, string[]> references) => References = references;

    /// <summary>Project name → names of directly referenced projects.</summary>
    public IReadOnlyDictionary<string, string[]> References { get; }

    public static ProjectGraph Load()
    {
        var root = FindRepositoryRoot();
        var projects = Directory.GetFiles(Path.Combine(root, "src"), "*.csproj", SearchOption.AllDirectories);
        var references = projects.ToDictionary(
            p => Path.GetFileNameWithoutExtension(p),
            p => XDocument.Load(p).Descendants("ProjectReference")
                .Select(r => Path.GetFileNameWithoutExtension(r.Attribute("Include")!.Value.Replace('\\', Path.DirectorySeparatorChar)))
                .ToArray());
        return new ProjectGraph(references);
    }

    /// <summary>All projects reachable from <paramref name="project"/> through references.</summary>
    public HashSet<string> TransitiveReferences(string project)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var stack = new Stack<string>(References[project]);
        while (stack.Count > 0)
        {
            var next = stack.Pop();
            if (seen.Add(next) && References.TryGetValue(next, out var children))
            {
                foreach (var child in children)
                {
                    stack.Push(child);
                }
            }
        }

        return seen;
    }

    public static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "BankingPlatform.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("BankingPlatform.sln not found above the test output directory.");
    }

    /// <summary>Banking.Modules.{Module}.{Layer} → (Module, Layer); null for non-module projects.</summary>
    public static (string Module, string Layer)? ParseModuleProject(string project)
    {
        var parts = project.Split('.');
        return parts.Length == 4 && parts[0] == "Banking" && parts[1] == "Modules" ? (parts[2], parts[3]) : null;
    }
}

using System.Reflection;
using System.Text.RegularExpressions;

namespace Workflow.ArchitectureTests;

/// <summary>The six product projects of the service: their compiled assemblies and their files in the source tree.</summary>
internal static partial class WorkflowProjects
{
    public const string Domain = "Workflow.Domain";
    public const string Contracts = "Workflow.Contracts";
    public const string Application = "Workflow.Application";
    public const string Infrastructure = "Workflow.Infrastructure";
    public const string Api = "Workflow.Api";
    public const string Client = "Platform.Workflow.Client";

    public static readonly string[] All = [Domain, Contracts, Application, Infrastructure, Api, Client];

    /// <summary>The folder that holds the six projects: backend/Platform/Workflow/src.</summary>
    public static string SourceRoot { get; } = Path.Combine(FindBackendRoot(), "Platform", "Workflow", "src");

    /// <summary>Loaded by name, not through a type: a project may still be empty.</summary>
    public static Assembly Load(string project) => Assembly.Load(project);

    /// <summary>The assemblies the compiled project uses.</summary>
    public static IReadOnlyList<string> References(string project) =>
        [.. Load(project).GetReferencedAssemblies().Select(reference => reference.Name!)];

    public static string ProjectFile(string project) => Path.Combine(SourceRoot, project, project + ".csproj");

    /// <summary>The projects the csproj of <paramref name="project"/> references, by name.</summary>
    public static IReadOnlyList<string> ProjectReferences(string project) =>
        [.. ProjectReference().Matches(File.ReadAllText(ProjectFile(project))).Select(match => match.Groups["name"].Value)];

    /// <summary>The packages the csproj of <paramref name="project"/> references.</summary>
    public static IReadOnlyList<string> PackageReferences(string project) =>
        [.. PackageReference().Matches(File.ReadAllText(ProjectFile(project))).Select(match => match.Groups["name"].Value)];

    private static string FindBackendRoot()
    {
        // A build with --artifacts-path puts the test binaries outside the source tree; this variable then names it.
        if (Environment.GetEnvironmentVariable("COMPANY_BACKEND_ROOT") is { Length: > 0 } root)
        {
            return root;
        }

        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Company.sln")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException("Company.sln not found above " + AppContext.BaseDirectory);
    }

    [GeneratedRegex(@"<ProjectReference\s+Include=""(?:[^""]*[\\/])?(?<name>[^""\\/]+)\.csproj""")]
    private static partial Regex ProjectReference();

    [GeneratedRegex(@"<PackageReference\s+Include=""(?<name>[^""]+)""")]
    private static partial Regex PackageReference();
}

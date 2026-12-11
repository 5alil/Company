namespace Workflow.ArchitectureTests;

/// <summary>
/// The boundary of docs/WORKFLOW-PLAN.md §0 and §12.1: the engine calls no service, keeps no state outside Oracle and
/// names no host. The first two tests carry the names the plan gives them in §9 (invariants 6 and 10).
/// </summary>
public class EngineBoundaryTests
{
    /// <summary>Libraries that call out over HTTP. The engine reaches other systems through Kafka only.</summary>
    private static readonly string[] OutboundHttpLibraries =
    [
        "System.Net.Http", "System.Net.Requests", "System.Net.WebClient", "Microsoft.Extensions.Http",
        "Refit", "RestSharp", "Flurl.Http", "Grpc.Net.Client",
    ];

    /// <summary>Redis and SignalR in every form a project could reference them.</summary>
    private static readonly string[] RedisAndSignalR =
    [
        "StackExchange.Redis", "BB.Redis", "BB.Caching", "ZiggyCreatures", "Microsoft.Extensions.Caching.StackExchangeRedis",
        "Microsoft.AspNetCore.SignalR",
    ];

    [Fact]
    public void engine_assemblies_make_no_http_calls()
    {
        var offenders = WorkflowProjects.All
            .SelectMany(project => WorkflowProjects.References(project)
                .Where(reference => IsOneOf(reference, OutboundHttpLibraries))
                .Select(reference => $"{project} -> {reference}"))
            .ToList();

        Assert.True(offenders.Count == 0,
            "The engine makes no outbound HTTP call: work another system must do is a job, taken from Kafka. Found: "
            + string.Join(", ", offenders));
    }

    [Fact]
    public void engine_source_names_no_host()
    {
        var files = Directory.EnumerateFiles(WorkflowProjects.SourceRoot, "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(WorkflowProjects.SourceRoot, file))
            .Where(HostWords.IsScanned)
            .Order(StringComparer.Ordinal)
            .ToList();
        Assert.NotEmpty(files);

        var offenders = new List<string>();
        foreach (var file in files)
        {
            var lines = File.ReadAllLines(Path.Combine(WorkflowProjects.SourceRoot, file));
            for (var i = 0; i < lines.Length; i++)
            {
                offenders.AddRange(HostWords.In(lines[i]).Select(token => $"{file}({i + 1}): {token}"));
            }
        }

        Assert.True(offenders.Count == 0,
            "The engine source names another system. Its words reach the engine only as data, so write the code and its "
            + "comments without them, or move a worked example into a folder named Examples or docs. A word of the "
            + "engine's own language goes into HostWords.EngineOwnTokens. Found:\n" + string.Join("\n", offenders));
    }

    [Fact]
    public void No_project_references_redis_or_signalr()
    {
        var compiled = WorkflowProjects.All
            .SelectMany(project => WorkflowProjects.References(project)
                .Where(reference => IsOneOf(reference, RedisAndSignalR))
                .Select(reference => $"{project} -> {reference}"));
        var declared = WorkflowProjects.All
            .SelectMany(project => WorkflowProjects.PackageReferences(project).Concat(WorkflowProjects.ProjectReferences(project))
                .Where(reference => IsOneOf(reference, RedisAndSignalR))
                .Select(reference => $"{project}.csproj -> {reference}"));

        Assert.Empty(compiled.Concat(declared));
    }

    /// <summary>True for a library of <paramref name="libraries"/> and for the packages under its name (X and X.Y).</summary>
    private static bool IsOneOf(string reference, string[] libraries) =>
        libraries.Any(library => reference == library || reference.StartsWith(library + ".", StringComparison.Ordinal));
}

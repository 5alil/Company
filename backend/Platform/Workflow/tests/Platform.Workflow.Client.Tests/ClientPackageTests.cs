using Workflow.Contracts;

namespace Platform.Workflow.Client.Tests;

/// <summary>
/// What a host gets by referencing the client package alone (docs/WORKFLOW-PLAN.md §7): the contracts of the service,
/// and nothing of the engine. This project references only <c>Platform.Workflow.Client</c>, so its output folder is
/// what the package brings along. The tests of the client's own types join it when those types are written.
/// </summary>
public class ClientPackageTests
{
    [Fact]
    public void The_package_carries_the_topic_a_host_sends_its_commands_to() =>
        Assert.Equal("workflow.commands.v1", WorkflowTopics.Commands);

    [Fact]
    public void The_package_carries_the_topics_a_host_reads() =>
        Assert.Equal(
            new[] { "workflow.cases.v1", "workflow.tasks.v1", "workflow.jobs.v1", "workflow.definitions.v1" },
            new[] { WorkflowTopics.Cases, WorkflowTopics.Tasks, WorkflowTopics.Jobs, WorkflowTopics.Definitions });

    [Fact]
    public void The_package_brings_no_engine_code_and_no_database_library()
    {
        var shipped = Directory.EnumerateFiles(AppContext.BaseDirectory, "*.dll")
            .Select(Path.GetFileNameWithoutExtension)
            .OfType<string>()
            .ToList();

        Assert.Contains("Platform.Workflow.Client", shipped);
        Assert.Contains("Workflow.Contracts", shipped);
        Assert.DoesNotContain(shipped, name =>
            name is "Workflow.Domain" or "Workflow.Application" or "Workflow.Infrastructure" or "Workflow.Api"
            || name.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal)
            || name.StartsWith("Oracle", StringComparison.Ordinal));
    }
}

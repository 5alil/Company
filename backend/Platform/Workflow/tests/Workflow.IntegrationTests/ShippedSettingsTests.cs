using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Workflow.Application.Configuration;
using Workflow.Infrastructure;

namespace Workflow.IntegrationTests;

/// <summary>
/// The settings files the host ships with (copied next to this assembly by the reference to <c>Workflow.Api</c>):
/// the names of docs/WORKFLOW-PLAN.md §0 and every key of §6.7 with its default.
/// </summary>
public class ShippedSettingsTests
{
    /// <summary>docs/WORKFLOW-PLAN.md §6.7, key by key.</summary>
    private static readonly Dictionary<string, string> DefaultsOfThePlan = new(StringComparer.Ordinal)
    {
        ["Engine:MaxAutomaticSteps"] = "32",
        ["Engine:CommandRetries"] = "3",
        ["Workers:Enabled"] = "true",
        ["Workers:TimerPollSeconds"] = "5",
        ["Workers:TimerBatch"] = "50",
        ["Workers:LeaseSeconds"] = "60",
        ["Workers:MaxTimerAttempts"] = "5",
        ["Jobs:DefaultLeaseSeconds"] = "300",
        ["Jobs:DefaultRetries"] = "3",
        ["Jobs:DefaultTimeout"] = "PT30M",
        ["Distribution:PassSeconds"] = "15",
        ["Definitions:CacheMinutes"] = "10",
        ["Retention:HistoryDays"] = "3650",
        ["Retention:MessagingDays"] = "14",
        ["Retention:IncidentDays"] = "90",
        ["Messages:KeepFor"] = "P7D",
    };

    private static readonly IConfiguration Shipped = Load("appsettings.json");

    private static readonly IConfiguration Development = Load("appsettings.Development.json");

    [Fact]
    public void The_workflow_section_holds_every_key_of_the_plan_with_its_default()
    {
        var shipped = Shipped.GetSection(WorkflowOptions.SectionName)
            .AsEnumerable(makePathsRelative: true)
            .Where(pair => pair.Value is not null)
            .Select(pair => $"{pair.Key} = {pair.Value!.ToLowerInvariant()}")
            .Order(StringComparer.Ordinal);

        var planned = DefaultsOfThePlan
            .Select(pair => $"{pair.Key} = {pair.Value.ToLowerInvariant()}")
            .Order(StringComparer.Ordinal);

        Assert.Equal(planned, shipped);
    }

    [Fact]
    public void The_shipped_values_are_the_defaults_of_the_options_class()
    {
        var bound = Shipped.GetSection(WorkflowOptions.SectionName).Get<WorkflowOptions>();

        Assert.NotNull(bound);
        Assert.Empty(bound.Validate());
        Assert.Equal(JsonSerializer.Serialize(new WorkflowOptions()), JsonSerializer.Serialize(bound));
    }

    [Fact]
    public void The_host_carries_the_names_of_the_plan()
    {
        Assert.Equal("workflow-api", Shipped["Kafka:ClientId"]);
        Assert.Equal("workflow-service", Shipped["Kafka:ConsumerGroupId"]);
        // Present and empty: every environment but Development sets it from a secret.
        Assert.Equal(string.Empty, Shipped.GetConnectionString(DependencyInjection.ConnectionStringName));
        Assert.Equal("WorkflowDb", DependencyInjection.ConnectionStringName);
    }

    [Fact]
    public void Development_points_at_the_local_stack_as_the_workflow_user()
    {
        Assert.StartsWith("User Id=WORKFLOW;", Development.GetConnectionString(DependencyInjection.ConnectionStringName), StringComparison.Ordinal);
        Assert.Equal("localhost:9092", Development["Kafka:BootstrapServers"]);
        Assert.Equal("workflow-api", Development["Kafka:ClientId"]);
        Assert.Equal("workflow-service", Development["Kafka:ConsumerGroupId"]);
    }

    [Fact]
    public void The_service_needs_no_redis_settings()
    {
        // The plan keeps every lease and lock in Oracle; a Redis section would mean a building block that needs one.
        Assert.False(Shipped.GetSection("Redis").Exists());
        Assert.False(Development.GetSection("Redis").Exists());
    }

    private static IConfiguration Load(string file) =>
        new ConfigurationBuilder().SetBasePath(AppContext.BaseDirectory).AddJsonFile(file, optional: false).Build();
}

using BB.Application.Idempotency;
using BB.Application.Jobs;
using BB.Application.Messaging;
using BB.Infrastructure.Health;
using BB.Messaging.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using Platform.Audit.Client.Capture;
using Workflow.Application;
using Workflow.Application.Configuration;
using Workflow.Infrastructure;
using Workflow.Infrastructure.Persistence;

namespace Workflow.IntegrationTests;

/// <summary>
/// What <c>AddWorkflowInfrastructure</c> registers, checked on a container built the way the host builds it. Nothing
/// here opens a connection: Oracle and Kafka are named in the settings but never reached.
/// </summary>
public class InfrastructureRegistrationTests
{
    [Fact]
    public void The_settings_are_bound_with_the_defaults_of_the_plan()
    {
        using var provider = Build();

        var options = provider.GetRequiredService<IOptions<WorkflowOptions>>().Value;

        Assert.Equal(32, options.Engine.MaxAutomaticSteps);
        Assert.True(options.Workers.Enabled);
        Assert.Equal("PT30M", options.Jobs.DefaultTimeout);
        Assert.Empty(options.Validate());
        // The application layer takes the settings themselves, with no options wrapper.
        Assert.Same(options, provider.GetRequiredService<WorkflowOptions>());
    }

    [Fact]
    public void A_setting_from_configuration_replaces_its_default()
    {
        using var provider = Build(("Workflow:Workers:Enabled", "false"), ("Workflow:Jobs:DefaultTimeout", "PT1H"));

        var options = provider.GetRequiredService<WorkflowOptions>();

        Assert.False(options.Workers.Enabled);
        Assert.Equal(TimeSpan.FromHours(1), options.Jobs.GetDefaultTimeout());
        Assert.Equal(50, options.Workers.TimerBatch);
    }

    [Fact]
    public void A_wrong_setting_stops_the_start_and_names_its_key()
    {
        using var provider = Build(("Workflow:Workers:TimerBatch", "0"), ("Workflow:Messages:KeepFor", "a week"));

        // What the host runs before it accepts a request (ValidateOnStart).
        var exception = Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IStartupValidator>().Validate());

        Assert.Contains(exception.Failures, failure => failure.StartsWith("Workflow:Workers:TimerBatch ", StringComparison.Ordinal));
        Assert.Contains(exception.Failures, failure => failure.StartsWith("Workflow:Messages:KeepFor ", StringComparison.Ordinal));
    }

    [Fact]
    public void Valid_settings_pass_the_check_at_start()
    {
        using var provider = Build();

        provider.GetRequiredService<IStartupValidator>().Validate();
    }

    [Fact]
    public void Readiness_waits_for_the_database_and_for_the_schema()
    {
        using var provider = Build();

        var ready = provider.GetRequiredService<IOptions<HealthCheckServiceOptions>>().Value.Registrations
            .Where(check => check.Tags.Contains(PlatformHealth.ReadinessTag))
            .Select(check => check.Name);

        // GET /health/ready runs the checks with this tag: the platform's connection check and the plan's schema check (§6.7).
        Assert.Equal(new[] { "database", "schema" }, ready.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Time_is_the_system_clock_until_a_test_replaces_it()
    {
        using var provider = Build();

        Assert.Same(TimeProvider.System, provider.GetRequiredService<TimeProvider>());
    }

    [Fact]
    public void The_platform_services_are_registered_on_the_workflow_database()
    {
        using var provider = Build();
        using var scope = provider.CreateScope();

        Assert.NotNull(provider.GetRequiredService<IJobLock>());
        Assert.NotNull(provider.GetRequiredService<IIdempotencyStore>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IOutbox>());
        var db = scope.ServiceProvider.GetRequiredService<WorkflowDbContext>();
        Assert.Contains("Oracle", db.Database.ProviderName, StringComparison.Ordinal);
    }

    [Fact]
    public void Audit_entries_are_added_before_the_outbox_looks_for_new_rows()
    {
        using var provider = Build();
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WorkflowDbContext>();

        var interceptors = db.GetService<IDbContextOptions>().FindExtension<CoreOptionsExtension>()!.Interceptors!.ToList();

        // The audit interceptor writes outbox rows; the outbox interceptor, which wakes the publisher, must see them.
        Assert.Equal(
            new[] { typeof(AuditSaveChangesInterceptor), typeof(OutboxSaveChangesInterceptor) },
            interceptors.Select(interceptor => interceptor.GetType()));
    }

    [Fact]
    public void A_missing_connection_string_is_refused_at_registration()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Kafka:BootstrapServers"] = "localhost:9092" })
            .Build();

        var exception = Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddWorkflowInfrastructure(configuration));

        Assert.Contains("WorkflowDb", exception.Message, StringComparison.Ordinal);
    }

    private static ServiceProvider Build(params (string Key, string Value)[] settings)
    {
        var values = new Dictionary<string, string?>
        {
            // Never opened: the registration needs the two values, not the servers behind them.
            ["ConnectionStrings:WorkflowDb"] = "User Id=WORKFLOW;Password=never-used;Data Source=localhost:1521/FREEPDB1",
            ["Kafka:BootstrapServers"] = "localhost:9092",
        };
        foreach (var (key, value) in settings)
        {
            values[key] = value;
        }

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddWorkflowApplication();
        services.AddWorkflowInfrastructure(new ConfigurationBuilder().AddInMemoryCollection(values).Build());
        return services.BuildServiceProvider(validateScopes: true);
    }
}

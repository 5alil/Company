using BB.Messaging.Outbox;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Workflow.Api;
using Workflow.Application.Features;
using Workflow.Application.Ports;
using Workflow.Domain;
using Workflow.Domain.Cases;
using Workflow.Infrastructure.Persistence;
using Workflow.Infrastructure.Workers;
using Workflow.TestSupport;

namespace Workflow.IntegrationTests;

public sealed class WorkflowOracleFactAttribute : FactAttribute
{
    public const string Connection = "WORKFLOW_ORACLE_TEST_CONNECTION";

    public WorkflowOracleFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(Connection)))
        {
            Skip = $"An isolated Workflow schema is required ({Connection}).";
        }
    }
}

public sealed class OracleRecoveryTests
{
    [WorkflowOracleFact]
    public async Task Two_claims_for_the_last_place_commit_one_assignment_and_absence_returns_it_once()
    {
        var person = Guid.NewGuid();
        var key = "buying.r" + Guid.NewGuid().ToString("N")[..12];
        var clock = new ManualTime(DateTimeOffset.UtcNow);
        var barrier = new SaveBarrier(db => db.ChangeTracker.Entries<WorkTask>().Any(entry =>
            entry.State == EntityState.Modified && entry.Entity.Status == WorkTaskStatus.Reserved));
        await using var app = Build(clock, barrier);
        await MigrateAsync(app);
        Task<T> Request<T>(Func<IServiceProvider, Task<T>> command) => RequestAsync(app, command);
        var document = DistributionFlowTests.Intake.Replace("buying.intake", key, StringComparison.Ordinal)
            .Replace("\"shortestQueue\"", "\"pull\"", StringComparison.Ordinal)
            .Replace("\"capacityPerPerson\": 2", "\"capacityPerPerson\": 1, \"returnAfterAbsence\": \"PT1M\"", StringComparison.Ordinal);
        var directory = await Request(sp => sp.GetRequiredService<DirectoryService>().UpsertAsync(
            new PersonRecord("buying", person, null, [("CLERKS", "*")], []), default));
        Assert.True(directory.IsSuccess, string.Join(", ", directory.Errors));
        var imported = await Request(sp => sp.GetRequiredService<DefinitionService>().ImportAsync(document, null, person, default));
        Assert.True(imported.IsSuccess, string.Join(", ", imported.Errors));
        var published = await Request(sp => sp.GetRequiredService<DefinitionService>().PublishAsync(imported.Value.Definition.Id, person, default));
        Assert.True(published.IsSuccess, string.Join(", ", published.Errors));
        async Task<Guid> Start(string businessKey)
        {
            var result = await Request(sp => sp.GetRequiredService<CaseService>().StartAsync(new(key, businessKey, null, null, null, person, null), default));
            Assert.True(result.IsSuccess, string.Join(", ", result.Errors));
            return Assert.Single(result.Value.Case.Tasks).Id;
        }
        var first = await Start("A");
        var second = await Start("B");
        var results = await Task.WhenAll(new[] { first, second }.Select(id =>
            Request(sp => sp.GetRequiredService<TaskService>().ClaimAsync(id, person, default))));
        var winner = Assert.Single(results, result => result.IsSuccess).Value;
        Assert.Equal(WorkflowErrors.Task.CapacityReached, Assert.Single(Assert.Single(results, result => result.IsFailure).Errors));
        var states = await Request(sp => sp.GetRequiredService<WorkflowDbContext>().Tasks.AsNoTracking()
            .Where(task => task.DefinitionKey == key).Select(task => task.Status).ToListAsync());
        Assert.Single(states, status => status == WorkTaskStatus.Ready);
        Assert.Single(states, status => status == WorkTaskStatus.Reserved);
        var away = await Request(sp => sp.GetRequiredService<DirectoryService>().SetAvailabilityAsync(person, false, null, null, null, default));
        Assert.True(away.IsSuccess);
        var rounds = app.Services.GetRequiredService<WorkerRounds>();
        Assert.Equal(0, await rounds.ReturnAbsentAsync(default));
        clock.Advance(TimeSpan.FromMinutes(1));
        await Task.WhenAll(rounds.ReturnAbsentAsync(default), rounds.ReturnAbsentAsync(default));
        var released = await Request(sp => sp.GetRequiredService<WorkflowDbContext>().Tasks.AsNoTracking().SingleAsync(task => task.Id == winner.Id));
        Assert.Equal(WorkTaskStatus.Ready, released.Status);
        Assert.Null(released.Assignee);
        var events = await Request(sp => sp.GetRequiredService<WorkflowDbContext>().Set<OutboxMessage>().AsNoTracking()
            .Where(row => row.Topic == "workflow.tasks.v1" && row.MessageKey == winner.CaseId.ToString("D")).Select(row => row.EventType).ToListAsync());
        Assert.Single(events, type => type == "TaskAssigned");
        Assert.Single(events, type => type == "TaskReleased");
    }

    [WorkflowOracleFact]
    public async Task Repair_after_restart_replays_the_accepted_job_result_on_the_original_visit()
    {
        var clock = new ManualTime(DateTimeOffset.UtcNow);
        var owner = Guid.NewGuid();
        var key = "buying.f" + Guid.NewGuid().ToString("N")[..12];
        var document = SampleDocuments.Settlement.Replace("buying.settlement", key, StringComparison.Ordinal)
            .Replace("\"receipt\": {", "\"score\": { \"type\": \"number\" }, \"receipt\": {", StringComparison.Ordinal)
            .Replace("\"trigger\": \"jobCompleted\", \"order\": 1", """
                "trigger": "jobCompleted", "order": 1, "effects": [{ "do": "setPriority", "value": { "$": "vars.score" } }]
                """, StringComparison.Ordinal);
        Guid caseId;
        Guid incidentId;
        Guid jobId;
        const string result = """{"reference":"bank-17"}""";
        await using (var host = Build(clock))
        {
            await MigrateAsync(host);
            Task<T> In<T>(Func<IServiceProvider, Task<T>> command) => RequestAsync(host, command);
            var imported = await In(sp => sp.GetRequiredService<DefinitionService>().ImportAsync(document, null, owner, default));
            Assert.True(imported.IsSuccess, string.Join(", ", imported.Errors));
            var published = await In(sp => sp.GetRequiredService<DefinitionService>().PublishAsync(imported.Value.Definition.Id, owner, default));
            Assert.True(published.IsSuccess, string.Join(", ", published.Errors));
            var started = await In(sp => sp.GetRequiredService<CaseService>().StartAsync(new(key, "PAYMENT", null, null, null, owner, null), default));
            Assert.True(started.IsSuccess, string.Join(", ", started.Errors));
            caseId = started.Value.Case.Id;
            var moved = await In(sp => sp.GetRequiredService<CaseService>().MoveAsync(caseId, "PAY", "Test payment", owner, null, default));
            Assert.True(moved.IsSuccess, string.Join(", ", moved.Errors));
            jobId = await In(sp => sp.GetRequiredService<WorkflowDbContext>().Jobs.Where(j => j.CaseId == caseId).Select(j => j.Id).SingleAsync());
            var accepted = await In(sp => sp.GetRequiredService<JobService>().CompleteAsync(jobId, result, null, default));
            Assert.True(accepted.IsSuccess, string.Join(", ", accepted.Errors));
            var stuck = await In(sp => sp.GetRequiredService<CaseService>().GetAsync(caseId, owner, default));
            Assert.Equal("Faulted", stuck.Value.Status);
            incidentId = Assert.Single(stuck.Value.Incidents).Id;
        }

        await using var restarted = Build(clock);
        Task<T> After<T>(Func<IServiceProvider, Task<T>> command) => RequestAsync(restarted, command);
        var refused = await After(sp => sp.GetRequiredService<OperationsService>().ResolveIncidentAsync(incidentId, owner, default));
        Assert.Equal(WorkflowErrors.Incident.StillFailing.Code, Assert.Single(refused.Errors).Code);
        var updated = await After(sp => sp.GetRequiredService<CaseService>().SetVariablesAsync(caseId, """{"score":7}""", owner, null, default));
        Assert.True(updated.IsSuccess, string.Join(", ", updated.Errors));
        var replayed = await After(sp => sp.GetRequiredService<OperationsService>().ResolveIncidentAsync(incidentId, owner, default));
        Assert.True(replayed.IsSuccess, string.Join(", ", replayed.Errors));
        var done = await After(sp => sp.GetRequiredService<CaseService>().GetAsync(caseId, owner, default));
        Assert.Equal(("Completed", "PAID", 7), (done.Value.Status, done.Value.Outcome, done.Value.Priority));
        Assert.Equal(result, await After(sp => sp.GetRequiredService<WorkflowDbContext>().Jobs.Where(j => j.Id == jobId).Select(j => j.Result).SingleAsync()));
        Assert.Equal(1, await After(sp => sp.GetRequiredService<WorkflowDbContext>().Set<OutboxMessage>()
            .CountAsync(row => row.MessageKey == caseId.ToString("D") && row.EventType == "CaseCompleted")));
    }

    [WorkflowOracleFact]
    public async Task Concurrent_starts_return_one_case_and_expired_job_lease_is_fenced()
    {
        var time = new ManualTime(DateTimeOffset.UtcNow);
        var starter = Guid.NewGuid();
        var key = "buying.j" + Guid.NewGuid().ToString("N")[..12];
        var barrier = new SaveBarrier(db => db.ChangeTracker.Entries<WorkflowCase>().Any(e => e.State == EntityState.Added));
        await using var host = Build(time, barrier);
        await MigrateAsync(host);
        Task<T> In<T>(Func<IServiceProvider, Task<T>> command) => RequestAsync(host, command);
        var document = SampleDocuments.Settlement.Replace("buying.settlement", key, StringComparison.Ordinal)
            .Replace("buying.pay", key, StringComparison.Ordinal);
        var imported = await In(sp => sp.GetRequiredService<DefinitionService>().ImportAsync(document, null, starter, default));
        Assert.True(imported.IsSuccess, string.Join(", ", imported.Errors));
        var published = await In(sp => sp.GetRequiredService<DefinitionService>().PublishAsync(imported.Value.Definition.Id, starter, default));
        Assert.True(published.IsSuccess, string.Join(", ", published.Errors));
        var input = new StartCaseInput(key, "ORDER-1", null, null, null, starter, null);
        var starts = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => In(sp => sp.GetRequiredService<CaseService>().StartAsync(input, default))));
        Assert.All(starts, s => Assert.True(s.IsSuccess, string.Join(", ", s.Errors)));
        Assert.Single(starts, s => s.Value.Created);
        var id = Assert.Single(starts.Select(s => s.Value.Case.Id).Distinct());
        var hidden = await In(sp => sp.GetRequiredService<CaseService>().StartAsync(input with { Starter = Guid.NewGuid() }, default));
        Assert.Equal(WorkflowErrors.Case.NotFound, Assert.Single(hidden.Errors));
        var moved = await In(sp => sp.GetRequiredService<CaseService>().MoveAsync(id, "PAY", "Confirm payment", starter, null, default));
        Assert.True(moved.IsSuccess, string.Join(", ", moved.Errors));
        var leases = await Task.WhenAll(new[] { "worker-a", "worker-b" }.Select(worker =>
            In(sp => sp.GetRequiredService<JobService>().ActivateAsync([key], 1, 30, worker, default))));
        var first = Assert.Single(leases.SelectMany(batch => batch.Value.Jobs));
        time.Advance(TimeSpan.FromSeconds(31));
        var next = await In(sp => sp.GetRequiredService<JobService>().ActivateAsync([key], 1, 30, "replacement", default));
        var replacement = Assert.Single(next.Value.Jobs);
        Assert.NotEqual(first.LeaseToken, replacement.LeaseToken);
        var stale = await In(sp => sp.GetRequiredService<JobService>().ExtendAsync(first.Id, first.LeaseToken!.Value, 60, default));
        Assert.Equal(WorkflowErrors.Job.LeaseLost, Assert.Single(stale.Errors));
        Assert.Equal(1, await In(sp => sp.GetRequiredService<WorkflowDbContext>().Set<OutboxMessage>()
            .CountAsync(e => e.MessageKey == id.ToString("D") && e.EventType == "CaseStarted")));
    }

    private static WebApplication Build(ManualTime clock, params IInterceptor[] interceptors)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Test", ContentRootPath = AppContext.BaseDirectory });
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Kafka:BootstrapServers"] = "kafka.invalid:9092",
            ["Authentication:Authority"] = "https://identity.invalid/",
        });
        builder.Services.AddSingleton<TimeProvider>(clock);
        builder.AddWorkflowService((_, options) => options.UseOracle(Environment.GetEnvironmentVariable(WorkflowOracleFactAttribute.Connection),
            oracle => oracle.UseOracleSQLCompatibility(OracleSQLCompatibility.DatabaseVersion23)
                .MigrationsHistoryTable("__EFMigrationsHistory", WorkflowDbContext.Schema)).AddInterceptors(interceptors));
        return builder.Build();
    }

    private static async Task<T> RequestAsync<T>(WebApplication app, Func<IServiceProvider, Task<T>> command)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await command(scope.ServiceProvider);
    }

    private static Task MigrateAsync(WebApplication app) =>
        RequestAsync(app, async sp =>
        {
            await sp.GetRequiredService<WorkflowDbContext>().Database.MigrateAsync();
            return true;
        });

    private sealed class SaveBarrier(Func<DbContext, bool> matches) : SaveChangesInterceptor
    {
        private readonly TaskCompletionSource _bothReady = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _count;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (matches(eventData.Context!))
            {
                if (Interlocked.Increment(ref _count) == 2) _bothReady.TrySetResult();
                await _bothReady.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
            }
            return result;
        }
    }
}

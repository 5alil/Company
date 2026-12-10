using BB.Jobs.Definitions;
using BB.Jobs.Execution;
using BB.Jobs.History;
using BB.Jobs.Hosting;
using BB.Observability;
using Hangfire;
using Hangfire.Storage;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BB.Jobs.Scheduling;

/// <summary>Hangfire's recurring jobs of the worker's schema, as the registrar needs them.</summary>
internal interface IRecurringJobStore
{
    IReadOnlyCollection<string> ListIds();

    void AddOrUpdate(JobDefinition definition);

    void Remove(string recurringJobId);
}

/// <summary><see cref="IRecurringJobStore"/> on Hangfire's <c>recurring-jobs</c> set and <see cref="IRecurringJobManager"/>.</summary>
internal sealed class HangfireRecurringJobStore(JobStorage storage, IRecurringJobManager manager) : IRecurringJobStore
{
    /// <summary>Hangfire's set of recurring job ids.</summary>
    private const string RecurringJobsSet = "recurring-jobs";

    public IReadOnlyCollection<string> ListIds()
    {
        using var connection = storage.GetConnection();
        return connection.GetAllItemsFromSet(RecurringJobsSet);
    }

    public void AddOrUpdate(JobDefinition definition) =>
        manager.AddOrUpdate(
            definition.Id,
            DispatcherJob.Create(definition.Id, "{}", definition.Queue),
            definition.Cron!,
            new RecurringJobOptions { TimeZone = JobDefinitionRegistry.TimeZoneOf(definition) });

    public void Remove(string recurringJobId) => manager.RemoveIfExists(recurringJobId);
}

/// <summary>
/// Brings Hangfire's recurring jobs in line with the definitions and JOB_SCHEDULES right now (what every replica does at
/// start). The management API calls it after a pause or resume, so the change takes effect at once on the shared storage;
/// other replicas read JOB_SCHEDULES when they start, so a pause survives restarts.
/// </summary>
public interface IRecurringJobSync
{
    Task SyncAsync(CancellationToken cancellationToken);
}

/// <summary>What one registration did.</summary>
/// <param name="Registered">Recurring definitions added to (or updated in) Hangfire.</param>
/// <param name="Removed">Hangfire recurring jobs removed: paused definitions and ids no definition has any more.</param>
/// <param name="MissingLocks">Definitions without a JOB_LOCK row: their runs fail until a migration adds it.</param>
internal sealed record RecurringJobSync(IReadOnlyList<string> Registered, IReadOnlyList<string> Removed, IReadOnlyList<string> MissingLocks);

/// <summary>
/// Registers the recurring definitions in Hangfire when the worker starts (docs/BACKGROUND-JOBS-PLAN.md §5
/// <c>Scheduling/</c>, D10): <c>AddOrUpdate</c> for every recurring definition that is not paused in JOB_SCHEDULES, and
/// <c>RemoveIfExists</c> for paused ones and for recurring jobs whose id no definition has any more (a removed
/// definition, or one that is no longer recurring). Every replica does it at start; it is idempotent. While Oracle is
/// unreachable it tries again every <c>Jobs:Server:RegistrationRetryDelay</c>.
/// </summary>
internal sealed partial class RecurringJobRegistrar(
    JobDefinitionRegistry registry,
    IRecurringJobStore recurringJobs,
    IJobScheduleStore schedules,
    IOptions<JobsOptions> options,
    ILogger<RecurringJobRegistrar> logger) : BackgroundService, IRecurringJobSync
{
    internal const string JobName = "jobs-recurring-registration";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            using (var run = BackgroundRun.Start(logger, JobName))
            {
                try
                {
                    await SyncAsync(stoppingToken);
                    return;
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception ex)
                {
                    run.Fail(ex, $"it is tried again in {options.Value.Server.RegistrationRetryDelay.TotalSeconds:0} s");
                }
            }

            try
            {
                await Task.Delay(options.Value.Server.RegistrationRetryDelay, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    Task IRecurringJobSync.SyncAsync(CancellationToken cancellationToken) => SyncAsync(cancellationToken);

    /// <summary>Brings Hangfire's recurring jobs in line with the definitions and JOB_SCHEDULES.</summary>
    internal async Task<RecurringJobSync> SyncAsync(CancellationToken cancellationToken)
    {
        var paused = await schedules.GetPausedAsync(cancellationToken);
        var active = registry.Recurring.Where(d => !paused.Contains(d.Id)).ToList();
        var activeIds = active.Select(d => d.Id).ToHashSet(StringComparer.Ordinal);

        foreach (var definition in active)
        {
            recurringJobs.AddOrUpdate(definition);
            Registered(logger, definition.Id, definition.Cron!, definition.TimeZone ?? "UTC");
        }

        var removed = new List<string>();
        foreach (var id in recurringJobs.ListIds().Where(id => !activeIds.Contains(id)).Order(StringComparer.Ordinal))
        {
            recurringJobs.Remove(id);
            removed.Add(id);
            Removed(logger, id, paused.Contains(id) ? "it is paused" : "no recurring definition has this id");
        }

        foreach (var definition in paused.Where(id => registry.TryGet(id, out var d) && d.Kind == JobKind.Recurring && !removed.Contains(id)))
        {
            // Paused and already absent from Hangfire: nothing to do, but say so once at start.
            Removed(logger, definition, "it is paused");
        }

        var lockNames = registry.Definitions.Where(d => !d.AllowConcurrent).Select(d => d.Id).ToList();
        var missingLocks = await schedules.FindMissingLocksAsync(lockNames, cancellationToken);
        if (missingLocks.Count > 0)
        {
            LocksMissing(logger, string.Join(", ", missingLocks));
        }

        return new RecurringJobSync([.. activeIds.Order(StringComparer.Ordinal)], removed, missingLocks);
    }

    [LoggerMessage(EventId = 1, Level = LogLevel.Information, Message = "Recurring job {DefinitionId} registered: {Cron} ({TimeZone})")]
    private static partial void Registered(ILogger logger, string definitionId, string cron, string timeZone);

    [LoggerMessage(EventId = 2, Level = LogLevel.Information, Message = "Recurring job {DefinitionId} is not scheduled: {Why}")]
    private static partial void Removed(ILogger logger, string definitionId, string why);

    [LoggerMessage(EventId = 3, Level = LogLevel.Error, Message = "JOB_LOCK has no row for {DefinitionIds}: their runs fail until a migration adds them (PlatformJobs.LockNames)")]
    private static partial void LocksMissing(ILogger logger, string definitionIds);
}

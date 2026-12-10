using BB.Infrastructure.Jobs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BB.Jobs.History;

/// <summary>A run's progress as the job last reported it.</summary>
/// <param name="Step">What the job is doing (<c>outbox</c>), at most 100 characters; optional.</param>
/// <param name="Done">Items done so far.</param>
/// <param name="Total">All items, when the job knows it.</param>
/// <param name="AtUtc">When it was reported.</param>
public sealed record JobProgress(string? Step, long Done, long? Total, DateTime AtUtc);

/// <summary>One state change of a run, as <see cref="JobHistoryStateFilter"/> saw it.</summary>
internal sealed record JobStateChange(
    string RunId,
    string DefinitionId,
    JobTrigger Trigger,
    Guid OperationId,
    string? InputJson,
    string? RequestedBy,
    DateTime CreatedAtUtc,
    JobRunState State,
    DateTime AtUtc,
    string? Reason,
    int? Attempt = null,
    DateTime? ScheduledForUtc = null,
    string? ServerName = null,
    string? ErrorId = null,
    string? ErrorMessage = null);

/// <summary>Writes of the run history (JOB_RUNS, JOB_RUN_EVENTS).</summary>
internal interface IJobHistoryStore
{
    /// <summary>Creates the run at its first state, updates it after, and adds one event. Synchronous: Hangfire's filters are.</summary>
    void RecordState(JobStateChange change);

    /// <summary>The trace of the attempt that just started.</summary>
    Task RecordStartAsync(string runId, string traceId, CancellationToken cancellationToken);

    Task UpdateProgressAsync(string runId, JobProgress progress, CancellationToken cancellationToken);

    /// <summary>
    /// Deletes up to about <paramref name="batchSize"/> runs created before <paramref name="cutoffUtc"/> that are
    /// finished, or untouched since the cutoff, with their events, in one transaction. Returns the runs deleted.
    /// </summary>
    Task<int> PurgeBatchAsync(DateTime cutoffUtc, int batchSize, CancellationToken cancellationToken);
}

/// <summary>Reads of JOB_SCHEDULES and JOB_LOCK for the recurring-job registration.</summary>
internal interface IJobScheduleStore
{
    /// <summary>Definition ids whose JOB_SCHEDULES row is paused.</summary>
    Task<IReadOnlySet<string>> GetPausedAsync(CancellationToken cancellationToken);

    /// <summary>The names among <paramref name="lockNames"/> that have no JOB_LOCK row (all of them without the table).</summary>
    Task<IReadOnlyList<string>> FindMissingLocksAsync(IReadOnlyCollection<string> lockNames, CancellationToken cancellationToken);
}

/// <summary>
/// <see cref="IJobHistoryStore"/> and <see cref="IJobScheduleStore"/> on the service's DbContext, whose model applies
/// <see cref="JobHistoryModelBuilderExtensions.ApplyJobHistory"/>. Each call uses a DbContext of its own.
/// </summary>
internal sealed class EfJobStore<TDbContext>(IServiceScopeFactory scopeFactory, TimeProvider timeProvider) : IJobHistoryStore, IJobScheduleStore
    where TDbContext : DbContext
{
    public void RecordState(JobStateChange change)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TDbContext>();
        var run = db.Set<JobRun>().SingleOrDefault(r => r.RunId == change.RunId);
        if (run is null)
        {
            run = JobRun.Create(change);
            db.Add(run);
        }

        run.Apply(change, timeProvider.GetUtcNow().UtcDateTime);
        db.Add(new JobRunEvent(change.RunId, change.AtUtc, change.State, run.Attempt, change.Reason, change.ErrorId));
        db.SaveChanges();
    }

    public async Task RecordStartAsync(string runId, string traceId, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TDbContext>();
        await db.Set<JobRun>().Where(r => r.RunId == runId)
            .ExecuteUpdateAsync(set => set.SetProperty(r => r.TraceId, traceId), cancellationToken);
    }

    public async Task UpdateProgressAsync(string runId, JobProgress progress, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TDbContext>();
        var step = JobRun.Cut(progress.Step, JobRunConfiguration.ProgressStepMaxLength);
        await db.Set<JobRun>().Where(r => r.RunId == runId).ExecuteUpdateAsync(
            set => set
                .SetProperty(r => r.ProgressStep, step)
                .SetProperty(r => r.ProgressDone, progress.Done)
                .SetProperty(r => r.ProgressTotal, progress.Total)
                .SetProperty(r => r.ProgressAtUtc, progress.AtUtc),
            cancellationToken);
    }

    public async Task<int> PurgeBatchAsync(DateTime cutoffUtc, int batchSize, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TDbContext>();

        // The batch ends at the creation time of the batchSize-th oldest candidate (no IN list of ids: Oracle caps them
        // at 1,000). Runs created at that same instant go too, so a batch can be a little larger.
        var batchEnd = await Candidates(db.Set<JobRun>(), cutoffUtc)
            .OrderBy(r => r.CreatedAtUtc)
            .Select(r => (DateTime?)r.CreatedAtUtc)
            .Skip(batchSize - 1)
            .FirstOrDefaultAsync(cancellationToken)
            ?? cutoffUtc;

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var runs = Candidates(db.Set<JobRun>(), cutoffUtc).Where(r => r.CreatedAtUtc <= batchEnd);
        await db.Set<JobRunEvent>()
            .Where(e => runs.Any(r => r.RunId == e.RunId))
            .ExecuteDeleteAsync(cancellationToken);
        var deleted = await runs.ExecuteDeleteAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return deleted;
    }

    public async Task<IReadOnlySet<string>> GetPausedAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TDbContext>();
        var paused = await db.Set<JobSchedule>().AsNoTracking().Where(s => s.Paused).Select(s => s.DefinitionId).ToListAsync(cancellationToken);
        return paused.ToHashSet(StringComparer.Ordinal);
    }

    public async Task<IReadOnlyList<string>> FindMissingLocksAsync(IReadOnlyCollection<string> lockNames, CancellationToken cancellationToken)
    {
        if (lockNames.Count == 0)
        {
            return [];
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TDbContext>();
        if (db.Model.FindEntityType(typeof(JobLock)) is null)
        {
            return [.. lockNames];
        }

        var present = await db.Set<JobLock>().AsNoTracking().Select(l => l.Name).ToListAsync(cancellationToken);
        return [.. lockNames.Except(present, StringComparer.Ordinal)];
    }

    /// <summary>
    /// Created before the cutoff and finished, or untouched since the cutoff (a run Hangfire lost, which would otherwise
    /// stay forever). The states are constants in the SQL (no collection parameter).
    /// </summary>
    private static IQueryable<JobRun> Candidates(IQueryable<JobRun> runs, DateTime cutoffUtc) =>
        runs.Where(r => r.CreatedAtUtc < cutoffUtc
            && (r.State == JobRunState.Succeeded || r.State == JobRunState.Skipped || r.State == JobRunState.Failed
                || r.State == JobRunState.Cancelled || r.UpdatedAtUtc < cutoffUtc));
}

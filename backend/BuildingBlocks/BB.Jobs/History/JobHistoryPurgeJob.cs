using System.ComponentModel.DataAnnotations;
using BB.Jobs.Definitions;
using BB.Jobs.Execution;
using BB.Jobs.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BB.Jobs.History;

/// <summary>Input of <c>&lt;service&gt;.jobs.history-purge</c>; null values take <c>Jobs:History</c>.</summary>
/// <param name="OlderThanDays">Runs created longer ago are deleted (default <c>Jobs:History:Days</c>, 90).</param>
/// <param name="BatchSize">Runs per batch and transaction (default <c>Jobs:History:PurgeBatchSize</c>, 1,000).</param>
public sealed record JobHistoryPurgeInput(
    [property: Range(1, 3650)] int? OlderThanDays = null,
    [property: Range(1, 10_000)] int? BatchSize = null);

/// <summary>
/// <c>&lt;service&gt;.jobs.history-purge</c> (D17, §7 "Retention"): deletes JOB_RUNS and their JOB_RUN_EVENTS older
/// than the retention, batch by batch, each batch in its own transaction, so a stopped run resumes where it was. Every
/// worker has it; <see cref="PlatformJobs"/> builds its definition.
/// </summary>
internal sealed partial class JobHistoryPurgeJob(
    IJobHistoryStore store,
    IOptions<JobsOptions> options,
    TimeProvider timeProvider,
    ILogger<JobHistoryPurgeJob> logger) : IJob<JobHistoryPurgeInput>
{
    public async Task ExecuteAsync(JobHistoryPurgeInput input, JobContext context, CancellationToken cancellationToken)
    {
        var settings = options.Value.History;
        var days = input.OlderThanDays ?? settings.Days;
        var batchSize = input.BatchSize ?? settings.PurgeBatchSize;
        var cutoff = timeProvider.GetUtcNow().UtcDateTime.AddDays(-days);

        long deleted = 0;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var batch = await store.PurgeBatchAsync(cutoff, batchSize, cancellationToken);
            deleted += batch;
            await context.ReportProgressAsync("runs", deleted, cancellationToken: cancellationToken);
            if (batch < batchSize)
            {
                break;
            }
        }

        Purged(logger, deleted, days);
    }

    [LoggerMessage(EventId = 1, Level = LogLevel.Information, Message = "Deleted {Deleted} job runs older than {Days} days with their events")]
    private static partial void Purged(ILogger logger, long deleted, int days);
}

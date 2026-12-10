using AuthZ.Application.Abstractions;
using AuthZ.Application.Features.UserAccess.Commands.ReconcileSnapshots;
using AuthZ.Infrastructure;
using BB.Application.Jobs;
using BB.Observability;

namespace AuthZ.Api.Snapshots;

/// <summary>
/// Once at startup, after the snapshot topic has been read: republishes the snapshot of every user whose latest snapshot
/// in the topic is missing or out of date. This heals a recreated or emptied topic (e.g. after
/// <c>docker compose down</c>) without anyone having to touch a role.
/// The check is a <see cref="BackgroundRun"/> (<c>labels.job: snapshot-reconciler</c>, its own trace, which the
/// republished snapshots carry on); a failure is logged once with an error id.
/// The check goes through <see cref="IJobLock"/> (round-3 A-02): when several pods start together (a rollout), one of
/// them reconciles and the others skip, as do pods starting within <see cref="MinimumGap"/> of the last check.
/// </summary>
internal sealed class SnapshotReconciler(
    IServiceScopeFactory scopeFactory,
    IJobLock jobLock,
    IPublishedSnapshots published,
    TimeProvider timeProvider,
    ILogger<SnapshotReconciler> logger) : BackgroundService
{
    internal const string JobName = AuthZJobs.SnapshotReconciler;

    /// <summary>A rollout starts pods a few seconds to a minute apart; one check covers all of them.</summary>
    internal static readonly TimeSpan MinimumGap = TimeSpan.FromMinutes(2);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            while (!published.IsReady)
            {
                await Task.Delay(TimeSpan.FromSeconds(1), timeProvider, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            return;
        }

        using var run = BackgroundRun.Start(logger, JobName);
        try
        {
            var outcome = await jobLock.RunAsync(JobName, MinimumGap, ReconcileAsync, stoppingToken);
            if (outcome != JobLockOutcome.Ran)
            {
                logger.LogInformation("Permission snapshots are checked by another pod: {Outcome}", outcome);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Host is stopping.
        }
        catch (Exception ex)
        {
            run.Fail(ex, "the snapshots are checked again at the next start");
        }
    }

    private async Task ReconcileAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var count = await scope.ServiceProvider.GetRequiredService<ReconcileSnapshotsCommandHandler>()
            .Handle(new ReconcileSnapshotsCommand(), cancellationToken);
        if (count == 0)
        {
            logger.LogInformation("Permission snapshots in Kafka match the database");
        }
        else
        {
            logger.LogInformation("Republished {Count} permission snapshots that were missing or out of date in Kafka", count);
        }
    }
}

using AuthZ.Application.Abstractions;
using AuthZ.Application.Features.UserAccess.Commands.ReconcileSnapshots;
using BB.Observability;

namespace AuthZ.Api.Snapshots;

/// <summary>
/// Once at startup, after the snapshot topic has been read: republishes the snapshot of every user whose latest snapshot
/// in the topic is missing or out of date. This heals a recreated or emptied topic (e.g. after
/// <c>docker compose down</c>) without anyone having to touch a role.
/// The check is a <see cref="BackgroundRun"/> (<c>labels.job: snapshot-reconciler</c>, its own trace, which the
/// republished snapshots carry on); a failure is logged once with an error id.
/// </summary>
internal sealed class SnapshotReconciler(
    IServiceScopeFactory scopeFactory,
    IPublishedSnapshots published,
    TimeProvider timeProvider,
    ILogger<SnapshotReconciler> logger) : BackgroundService
{
    internal const string JobName = "snapshot-reconciler";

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
            await using var scope = scopeFactory.CreateAsyncScope();
            var count = await scope.ServiceProvider.GetRequiredService<ReconcileSnapshotsCommandHandler>()
                .Handle(new ReconcileSnapshotsCommand(), stoppingToken);
            if (count == 0)
            {
                logger.LogInformation("Permission snapshots in Kafka match the database");
            }
            else
            {
                logger.LogInformation("Republished {Count} permission snapshots that were missing or out of date in Kafka", count);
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
}

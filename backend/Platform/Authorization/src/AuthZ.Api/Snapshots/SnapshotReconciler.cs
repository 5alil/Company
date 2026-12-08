using AuthZ.Application.Abstractions;
using AuthZ.Application.Features.UserAccess.Commands.ReconcileSnapshots;

namespace AuthZ.Api.Snapshots;

/// <summary>
/// Once at startup, after the snapshot topic has been read: republishes the snapshot of every user whose latest snapshot
/// in the topic is missing or out of date. This heals a recreated or emptied topic (e.g. after
/// <c>docker compose down</c>) without anyone having to touch a role.
/// </summary>
internal sealed class SnapshotReconciler(
    IServiceScopeFactory scopeFactory,
    IPublishedSnapshots published,
    TimeProvider timeProvider,
    ILogger<SnapshotReconciler> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            while (!published.IsReady)
            {
                await Task.Delay(TimeSpan.FromSeconds(1), timeProvider, stoppingToken);
            }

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
            logger.LogError(ex, "Checking the permission snapshots in Kafka failed; they are checked again at the next start");
        }
    }
}

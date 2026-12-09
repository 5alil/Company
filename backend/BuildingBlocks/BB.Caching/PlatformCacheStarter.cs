using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace BB.Caching;

/// <summary>
/// Builds the cache when the host starts: FusionCache subscribes to the backplane when it is created, and a pod must
/// be subscribed before it caches anything, or it could miss an invalidation sent meanwhile. Never waits for Redis
/// (the subscription completes in the background, and again after every reconnect).
/// </summary>
internal sealed class PlatformCacheStarter(IServiceProvider services) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        _ = services.GetRequiredService<HybridCache>();
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}

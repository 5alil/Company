using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BB.Redis;

/// <summary>
/// Creates both multiplexers when the host starts, in the background: startup never waits for Redis, and the
/// "connected" / "not reachable" line appears even before anything uses Redis.
/// </summary>
internal sealed class RedisConnectionStarter(IRedisConnections connections, ILoggerFactory loggerFactory) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        var logger = loggerFactory.CreateLogger(RedisLog.Category);
        foreach (var role in Enum.GetValues<RedisRole>())
        {
            _ = Task.Run(
                () =>
                {
                    try
                    {
                        _ = connections.Get(role);
                    }
                    catch (Exception exception)
                    {
                        // Not expected with abortConnect=false; the next use of the role tries again (and throws there).
                        RedisLog.ConnectFailedUnexpectedly(logger, exception, role);
                    }
                },
                CancellationToken.None);
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}

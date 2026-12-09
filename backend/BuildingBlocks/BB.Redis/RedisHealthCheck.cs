using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace BB.Redis;

/// <summary>
/// <c>redis</c>: PING on both roles. Registered <b>without</b> the readiness tag (decision D10): a Redis outage shows up
/// here and in the connection log, never in <c>/health/ready</c>, so a Redis failover cannot take every pod out of the
/// load balancer at once.
/// </summary>
internal sealed class RedisHealthCheck(IRedisConnections connections) : IHealthCheck
{
    public const string Name = "redis";

    /// <summary>The only tag. Never <c>ready</c>.</summary>
    public const string Tag = "redis";

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var data = new Dictionary<string, object>();
        var down = new List<RedisRole>();
        foreach (var role in Enum.GetValues<RedisRole>())
        {
            var key = role.ToString().ToLowerInvariant();
            var multiplexer = connections.Get(role);
            if (!multiplexer.IsConnected)
            {
                // Without a connection a PING would wait in the reconnect backlog until it times out.
                down.Add(role);
                data[key] = "not connected";
                continue;
            }

            try
            {
                var latency = await multiplexer.GetDatabase().PingAsync().WaitAsync(cancellationToken);
                data[key] = $"{latency.TotalMilliseconds:0.#} ms";
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                down.Add(role);
                data[key] = exception.GetType().Name;
            }
        }

        return down.Count == 0
            ? HealthCheckResult.Healthy("Both Redis roles answer PING.", data)
            : new HealthCheckResult(context.Registration.FailureStatus, $"Redis {string.Join(" and ", down)} down.", data: data);
    }
}

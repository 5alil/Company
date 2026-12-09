using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using Platform.Authorization.Client.Cache;

namespace Platform.Authorization.Client.Tests;

/// <summary>Round-2 A-06: a pod whose permission snapshots may be stale leaves the load balancer.</summary>
public sealed class PermissionFreshnessTests
{
    private readonly ManualClock _clock = new(new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero));
    private readonly PermissionCache _cache = new();

    [Fact]
    public async Task Not_ready_while_the_topic_is_still_loading()
    {
        Assert.Equal(HealthStatus.Unhealthy, await StatusAsync());
    }

    [Fact]
    public async Task Ready_while_the_consumer_was_caught_up_recently()
    {
        _cache.MarkCaughtUp(_clock.GetUtcNow());
        _cache.MarkReady();
        _clock.Advance(TimeSpan.FromSeconds(90));

        Assert.Equal(HealthStatus.Healthy, await StatusAsync());
    }

    [Fact]
    public async Task Not_ready_once_the_last_catch_up_is_older_than_the_limit()
    {
        _cache.MarkCaughtUp(_clock.GetUtcNow());
        _cache.MarkReady();
        _clock.Advance(TimeSpan.FromMinutes(2) + TimeSpan.FromSeconds(1));

        var result = await CheckAsync();

        Assert.Equal(HealthStatus.Unhealthy, result.Status);
        Assert.Contains("stale", result.Description, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Ready_again_when_the_consumer_catches_up()
    {
        _cache.MarkReady();
        _clock.Advance(TimeSpan.FromMinutes(10));
        Assert.Equal(HealthStatus.Unhealthy, await StatusAsync());

        _cache.MarkCaughtUp(_clock.GetUtcNow());

        Assert.Equal(HealthStatus.Healthy, await StatusAsync());
    }

    [Fact]
    public async Task A_zero_limit_turns_the_staleness_check_off()
    {
        _cache.MarkReady();
        _clock.Advance(TimeSpan.FromDays(1));

        Assert.Equal(HealthStatus.Healthy, await StatusAsync(TimeSpan.Zero));
    }

    private async Task<HealthStatus> StatusAsync(TimeSpan? staleAfter = null) => (await CheckAsync(staleAfter)).Status;

    private Task<HealthCheckResult> CheckAsync(TimeSpan? staleAfter = null) =>
        new PermissionCacheHealthCheck(
                _cache,
                Options.Create(new PermissionCacheOptions { StaleAfter = staleAfter ?? TimeSpan.FromMinutes(2) }),
                _clock)
            .CheckHealthAsync(new HealthCheckContext());

    private sealed class ManualClock(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }
}

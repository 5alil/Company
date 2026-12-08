using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Platform.Authorization.Client.Cache;

/// <summary>Readiness: unhealthy until the permission cache has read the whole snapshot topic (docs/AUTH-PLAN.md §7).</summary>
internal sealed class PermissionCacheHealthCheck(PermissionCache cache) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default) =>
        Task.FromResult(cache.IsReady
            ? HealthCheckResult.Healthy($"{cache.Count} users' permissions loaded.")
            : HealthCheckResult.Unhealthy("Permission snapshots are still loading."));
}

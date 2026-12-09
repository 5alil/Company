using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Notification.Api.Topics;

/// <summary>Readiness: unhealthy until the topic manifests were read to the end of their topic.</summary>
internal sealed class RealtimeTopicCatalogHealthCheck(RealtimeTopicCatalog catalog) : IHealthCheck
{
    public const string Name = "realtime-topics";

    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default) =>
        Task.FromResult(catalog.IsReady
            ? HealthCheckResult.Healthy($"{catalog.TopicCount} realtime topics of {catalog.ServiceCount} services loaded.")
            : HealthCheckResult.Unhealthy("Realtime topic manifests are still loading."));
}

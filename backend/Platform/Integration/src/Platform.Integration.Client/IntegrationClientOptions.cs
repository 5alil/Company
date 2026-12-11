namespace Platform.Integration.Client;

/// <summary>
/// Section <c>Integration:Client</c> of a calling service (docs/INTEGRATION-PLAN.md §7 "Client side defaults"): per
/// capability timeouts, e.g. <c>Integration:Client:Timeouts:party-verification = 00:00:05</c>. A capability without one
/// uses <c>Grpc:Clients:integration:Timeout</c> (10 s by default for Integration). The transport settings (address
/// <c>dns:///integration-api-grpc.&lt;namespace&gt;.svc.cluster.local:8081</c>, retries, circuit breaker) are
/// <c>Grpc:Clients:integration</c> (BB.Grpc).
/// </summary>
public sealed class IntegrationClientOptions
{
    public const string SectionName = "Integration:Client";

    public Dictionary<string, TimeSpan> Timeouts { get; set; } = new(StringComparer.Ordinal);

    public TimeSpan? TimeoutFor(string capabilityId) => Timeouts.TryGetValue(capabilityId, out var timeout) ? timeout : null;
}

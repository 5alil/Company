namespace Integration.Contracts;

/// <summary>
/// Kafka topics of the Integration service (docs/INTEGRATION-PLAN.md D11, D14, §17). Used from phase I4 (requests and
/// results) and I5 (inbound events); listed now for the ACL table in deploy/kafka/README.md.
/// </summary>
public static class Topics
{
    /// <summary>Async requests of every caller, written through the caller's outbox; consumed by Integration.Worker.</summary>
    public const string Requests = "integration.requests.v1";

    /// <summary>Results of async requests for one caller service (only that service may read it).</summary>
    public static string ResultsFor(string service) => $"integration.results.{service}.v1";

    /// <summary>Partner webhooks of one capability, mapped to internal events.</summary>
    public static string InboundFor(string capabilityId) => $"integration.inbound.{capabilityId}.v1";
}

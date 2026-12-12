using System.Diagnostics;
using System.Diagnostics.Metrics;
using Integration.Domain.Calls.Enums;
using Polly.CircuitBreaker;

namespace Integration.Infrastructure.Invocation;

/// <summary>
/// Integration's metrics on the <c>Company.Integration</c> meter (docs/INTEGRATION-PLAN.md §15), exported by
/// BB.Observability as <c>integration_calls_total{connection,operation,direction,outcome}</c>,
/// <c>integration_call_duration_seconds{connection,operation}</c> and <c>integration_circuit_state{connection,operation}</c>
/// (0 closed, 1 open, 2 half-open, 3 isolated; per pod).
/// </summary>
internal sealed class IntegrationMetrics : IDisposable
{
    public const string MeterName = "Company.Integration";

    private readonly Meter _meter = new(MeterName);
    private readonly Counter<long> _calls;
    private readonly Histogram<double> _duration;
    private readonly Counter<long> _inbound;

    public IntegrationMetrics(SyncResilience resilience)
    {
        _calls = _meter.CreateCounter<long>("integration.calls", description: "Calls made or received by Integration, by outcome.");
        _inbound = _meter.CreateCounter<long>("integration.inbound", description: "Partner webhooks and queries by outcome: webhooks on the Gateway "
            + "Accepted, Duplicate, Unauthorized, RateLimited, TooLarge, Invalid, on the worker Processed, Failed; queries Success, "
            + "Invalid, Rejected, Unavailable, Timeout, NotConfigured, Unauthorized, Forbidden, RateLimited, TooLarge.");
        _duration = _meter.CreateHistogram<double>("integration.call.duration", unit: "s", description: "Duration of Integration calls.");
        _meter.CreateObservableGauge(
            "integration.circuit.state",
            () => resilience.States.Select(s => new Measurement<int>(
                CircuitValue(s.Circuit),
                new KeyValuePair<string, object?>("connection", s.ConnectionId),
                new KeyValuePair<string, object?>("operation", s.OperationId))),
            description: "Sync circuit breaker per connection and operation on this pod: 0 closed, 1 open, 2 half-open, 3 isolated.");
    }

    public void Record(string? connection, string operation, CallDirection direction, CallOutcome outcome, TimeSpan elapsed)
    {
        var tags = new TagList
        {
            { "connection", connection ?? "none" },
            { "operation", operation },
            { "direction", direction.ToString() },
            { "outcome", outcome.ToString() },
        };
        _calls.Add(1, tags);
        _duration.Record(elapsed.TotalSeconds, new TagList { { "connection", connection ?? "none" }, { "operation", operation } });
    }

    /// <summary><c>integration_inbound_total{partner,event,outcome}</c> (§15). Unknown keys count as partner "unknown".</summary>
    public void Inbound(string? partnerId, string eventType, string outcome) =>
        _inbound.Add(1, new TagList { { "partner", partnerId ?? "unknown" }, { "event", eventType }, { "outcome", outcome } });

    public void Dispose() => _meter.Dispose();

    private static int CircuitValue(CircuitState state) => state switch
    {
        CircuitState.Closed => 0,
        CircuitState.Open => 1,
        CircuitState.HalfOpen => 2,
        _ => 3,
    };
}

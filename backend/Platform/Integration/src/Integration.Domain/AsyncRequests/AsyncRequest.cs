using Integration.Domain.AsyncRequests.Enums;

namespace Integration.Domain.AsyncRequests;

/// <summary>
/// An async request received from <c>integration.requests.v1</c> (docs/INTEGRATION-PLAN.md §8 <c>INT_ASYNC_REQUESTS</c>).
/// The request id is the idempotency key end to end. Phase I2 creates the table; the worker's behaviour comes with I4.
/// </summary>
public sealed class AsyncRequest
{
    private AsyncRequest(Guid id, string operationId, string caller, string payloadJson, DateTime nowUtc)
    {
        Id = id;
        OperationId = operationId;
        Caller = caller;
        PayloadJson = payloadJson;
        State = AsyncRequestState.Pending;
        CreatedAtUtc = nowUtc;
        UpdatedAtUtc = nowUtc;
    }

    public Guid Id { get; private init; }

    public string OperationId { get; private init; }

    public string Caller { get; private init; }

    public string? CorrelationId { get; private init; }

    public string? OrderingKey { get; private init; }

    public string PayloadJson { get; private init; }

    public string? TraceParent { get; private init; }

    public AsyncRequestState State { get; private set; }

    public int Attempts { get; private set; }

    public DateTime? NextAttemptAtUtc { get; private set; }

    /// <summary>A worker pod owns the attempt until then (a killed pod's row is retried after it).</summary>
    public DateTime? LeaseUntilUtc { get; private set; }

    public string? ConnectionId { get; private set; }

    public string? LastErrorId { get; private set; }

    public Guid? LastCallId { get; private set; }

    public DateTime CreatedAtUtc { get; private init; }

    public DateTime UpdatedAtUtc { get; private set; }

    public DateTime? CompletedAtUtc { get; private set; }

    public static AsyncRequest Receive(
        Guid id, string operationId, string caller, string payloadJson, string? correlationId, string? orderingKey, string? traceParent, DateTime nowUtc) =>
        new(id, operationId, caller, payloadJson, nowUtc)
        {
            CorrelationId = correlationId,
            OrderingKey = orderingKey,
            TraceParent = traceParent,
        };

#pragma warning disable CS8618 // Used by EF Core only.
    private AsyncRequest()
    {
    }
#pragma warning restore CS8618
}

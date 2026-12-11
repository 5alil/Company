using Integration.Domain.InboundMessages.Enums;

namespace Integration.Domain.InboundMessages;

/// <summary>
/// A partner webhook as received by the Gateway (docs/INTEGRATION-PLAN.md D14, §9 <c>INT_INBOUND_MESSAGES</c>): stored
/// before it is processed, the partner's event id unique per partner. Phase I2 creates the table; I5 fills it.
/// </summary>
public sealed class InboundMessage
{
    /// <summary>Largest accepted body, in bytes (the Gateway refuses bigger ones).</summary>
    public const int MaxBodyBytes = 256 * 1024;

    private InboundMessage(Guid id, string partnerId, string eventType, string eventId, string body, DateTime nowUtc)
    {
        Id = id;
        PartnerId = partnerId;
        EventType = eventType;
        EventId = eventId;
        Body = body;
        State = InboundMessageState.Received;
        ReceivedAtUtc = nowUtc;
    }

    /// <summary>The receipt id returned to the partner.</summary>
    public Guid Id { get; private init; }

    public string PartnerId { get; private init; }

    public string EventType { get; private init; }

    public string EventId { get; private init; }

    public string Body { get; private init; }

    public InboundMessageState State { get; private set; }

    public int Attempts { get; private set; }

    public string? LastErrorId { get; private set; }

    public string? TraceId { get; private init; }

    public DateTime ReceivedAtUtc { get; private init; }

    public DateTime? ProcessedAtUtc { get; private set; }

    public static InboundMessage Receive(Guid id, string partnerId, string eventType, string eventId, string body, string? traceId, DateTime nowUtc) =>
        new(id, partnerId, eventType, eventId, body, nowUtc) { TraceId = traceId };

#pragma warning disable CS8618 // Used by EF Core only.
    private InboundMessage()
    {
    }
#pragma warning restore CS8618
}

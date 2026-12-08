namespace BB.Messaging.Outbox;

/// <summary>An integration event waiting in the service's database to be sent to Kafka (one row of OUTBOX_MESSAGES).</summary>
public sealed class OutboxMessage
{
    private OutboxMessage(Guid messageId, string topic, string messageKey, string eventType, string payload, DateTime occurredAtUtc)
    {
        MessageId = messageId;
        Topic = topic;
        MessageKey = messageKey;
        EventType = eventType;
        Payload = payload;
        OccurredAtUtc = occurredAtUtc;
    }

    /// <summary>Database sequence: messages are sent in this order.</summary>
    public long Id { get; private set; }

    /// <summary>Unique message id, sent as the <c>message-id</c> header. Consumers use it to drop duplicates.</summary>
    public Guid MessageId { get; private set; }

    public string Topic { get; private set; }

    public string MessageKey { get; private set; }

    public string EventType { get; private set; }

    /// <summary>The event serialized as JSON.</summary>
    public string Payload { get; private set; }

    public DateTime OccurredAtUtc { get; private set; }

    /// <summary>When the broker acknowledged the message; null while it waits.</summary>
    public DateTime? ProcessedAtUtc { get; private set; }

    public int Attempts { get; private set; }

    public string? LastError { get; private set; }

    public static OutboxMessage Create(string topic, string messageKey, string eventType, string payload, DateTime occurredAtUtc) =>
        new(Guid.NewGuid(), topic, messageKey, eventType, payload, occurredAtUtc);

    public void MarkPublished(DateTime nowUtc)
    {
        Attempts++;
        ProcessedAtUtc = nowUtc;
        LastError = null;
    }

    public void MarkFailed(string error)
    {
        Attempts++;
        LastError = error.Length > OutboxMessageConfiguration.LastErrorMaxLength
            ? error[..OutboxMessageConfiguration.LastErrorMaxLength]
            : error;
    }

#pragma warning disable CS8618 // Used by EF Core only.
    private OutboxMessage()
    {
    }
#pragma warning restore CS8618
}

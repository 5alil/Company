using System.Text;
using System.Text.Json;
using Confluent.Kafka;

namespace BB.Messaging;

/// <summary>
/// Kafka message layout shared by every service: key = partition key, value = the event as JSON,
/// headers = <see cref="MessageId"/> (for de-duplication) and <see cref="EventType"/> (for dispatch).
/// </summary>
public static class MessageHeaders
{
    public const string MessageId = "message-id";
    public const string EventType = "event-type";

    /// <summary>JSON settings of event payloads (camelCase, as in the HTTP APIs).</summary>
    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static string? GetString(this Headers headers, string name) =>
        headers.TryGetLastBytes(name, out var bytes) ? Encoding.UTF8.GetString(bytes) : null;
}

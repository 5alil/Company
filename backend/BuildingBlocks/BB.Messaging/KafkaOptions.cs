namespace BB.Messaging;

/// <summary>Settings of the "Kafka" configuration section.</summary>
public sealed class KafkaOptions
{
    public const string SectionName = "Kafka";

    /// <summary>Comma-separated broker list, e.g. <c>localhost:9092</c>. Required.</summary>
    public string BootstrapServers { get; set; } = string.Empty;

    /// <summary>Name of this service in broker logs and metrics, e.g. <c>inventory-api</c>.</summary>
    public string ClientId { get; set; } = "company-service";

    /// <summary>Consumer group of this service's consumers. Every instance of the service shares it.</summary>
    public string ConsumerGroupId { get; set; } = string.Empty;

    /// <summary>
    /// Fallback poll of the outbox publisher. Commits in this process wake it at once; the poll retries failed sends
    /// (e.g. while Kafka was down) and picks up rows written by other processes.
    /// </summary>
    public TimeSpan OutboxPollingInterval { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>Most outbox messages sent per round.</summary>
    public int OutboxBatchSize { get; set; } = 50;

    /// <summary>Wait before a consumer retries a message whose handler failed.</summary>
    public TimeSpan ConsumerRetryDelay { get; set; } = TimeSpan.FromSeconds(5);
}

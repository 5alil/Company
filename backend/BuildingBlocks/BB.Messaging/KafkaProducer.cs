using Confluent.Kafka;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BB.Messaging;

/// <summary>
/// The service's single Kafka producer (thread-safe, meant to live as long as the app).
/// Idempotent + acks=all: the broker writes each message once and only acknowledges it when it is stored.
/// </summary>
public sealed class KafkaProducer : IDisposable
{
    public KafkaProducer(IOptions<KafkaOptions> options, ILogger<KafkaProducer> logger)
    {
        var settings = options.Value;
        var config = new ProducerConfig
        {
            BootstrapServers = settings.BootstrapServers,
            ClientId = settings.ClientId,
            Acks = Acks.All,
            EnableIdempotence = true,
            // Fail a send after 15 s instead of the 5 min default, so the outbox row records the error and is retried.
            MessageTimeoutMs = 15_000,
        };

        Producer = new ProducerBuilder<string, string>(config)
            .SetErrorHandler((_, error) => logger.LogWarning("Kafka producer: {Reason}", error.Reason))
            .Build();
    }

    /// <summary>Tests: a producer that does not talk to a broker.</summary>
    internal KafkaProducer(IProducer<string, string> producer) => Producer = producer;

    public IProducer<string, string> Producer { get; }

    public void Dispose()
    {
        Producer.Flush(TimeSpan.FromSeconds(5));
        Producer.Dispose();
    }
}

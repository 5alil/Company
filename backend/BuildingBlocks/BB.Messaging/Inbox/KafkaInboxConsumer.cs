using System.Text.Json;
using Confluent.Kafka;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BB.Messaging.Inbox;

/// <summary>
/// Base class of a Kafka consumer that handles each message exactly once in its effects:
/// <list type="number">
/// <item>message id already in INBOX_MESSAGES → skip (a redelivery);</item>
/// <item>otherwise the derived class handles it, and its changes + the inbox row are saved in ONE transaction;</item>
/// <item>only then is the offset stored (committed to Kafka in the background).</item>
/// </list>
/// A failing handler is retried (the consumer seeks back to the same offset) after <see cref="KafkaOptions.ConsumerRetryDelay"/>.
/// </summary>
/// <typeparam name="TDbContext">The service's DbContext; it must apply <see cref="InboxMessageConfiguration"/>.</typeparam>
public abstract class KafkaInboxConsumer<TDbContext>(
    IServiceScopeFactory scopeFactory,
    IOptions<KafkaOptions> options,
    TimeProvider timeProvider,
    ILogger logger) : BackgroundService
    where TDbContext : DbContext
{
    private readonly KafkaOptions _options = options.Value;

    /// <summary>Topic to subscribe to.</summary>
    protected abstract string Topic { get; }

    /// <summary>
    /// Applies one event. Use services from <paramref name="services"/> (the message's scope) and do NOT call
    /// SaveChanges: the base class saves once, together with the inbox row.
    /// </summary>
    /// <returns>False when the event type is unknown to this consumer (logged and skipped).</returns>
    protected abstract Task<bool> HandleAsync(string eventType, string payload, IServiceProvider services, CancellationToken cancellationToken);

    // Consume() blocks, so the loop gets its own thread instead of holding up the host's start.
    protected override Task ExecuteAsync(CancellationToken stoppingToken) =>
        Task.Factory.StartNew(() => ConsumeLoopAsync(stoppingToken), stoppingToken, TaskCreationOptions.LongRunning, TaskScheduler.Default).Unwrap();

    private async Task ConsumeLoopAsync(CancellationToken stoppingToken)
    {
        if (string.IsNullOrWhiteSpace(_options.ConsumerGroupId))
        {
            throw new InvalidOperationException($"'{KafkaOptions.SectionName}:{nameof(KafkaOptions.ConsumerGroupId)}' is required to consume {Topic}.");
        }

        var config = new ConsumerConfig
        {
            BootstrapServers = _options.BootstrapServers,
            ClientId = _options.ClientId,
            GroupId = _options.ConsumerGroupId,
            // A new consumer group starts from the oldest message still in the topic, so nothing is missed.
            AutoOffsetReset = AutoOffsetReset.Earliest,
            // Offsets are stored by hand after a message is handled, and committed in the background.
            EnableAutoCommit = true,
            EnableAutoOffsetStore = false,
        };

        using var consumer = new ConsumerBuilder<string, string>(config)
            .SetErrorHandler((_, error) => logger.LogWarning("Kafka consumer ({Topic}): {Reason}", Topic, error.Reason))
            .SetPartitionsAssignedHandler((_, partitions) =>
                logger.LogInformation("Consumer group {Group} got {Topic} partitions [{Partitions}]",
                    _options.ConsumerGroupId, Topic, string.Join(", ", partitions.Select(p => p.Partition.Value))))
            .Build();

        consumer.Subscribe(Topic);
        logger.LogInformation("Consuming {Topic} as group {Group}", Topic, _options.ConsumerGroupId);

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                ConsumeResult<string, string>? result;
                try
                {
                    result = consumer.Consume(stoppingToken);
                }
                catch (ConsumeException ex)
                {
                    logger.LogWarning("Kafka consume error on {Topic}: {Reason}", Topic, ex.Error.Reason);
                    continue;
                }

                if (result?.Message is null)
                {
                    continue;
                }

                try
                {
                    await ProcessAsync(result, stoppingToken);
                    consumer.StoreOffset(result);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Handling {Topic} [partition {Partition} @ offset {Offset}] failed; retrying in {Delay}",
                        Topic, result.Partition.Value, result.Offset.Value, _options.ConsumerRetryDelay);

                    // Read the same message again next time: nothing after it on this partition is handled first.
                    consumer.Seek(result.TopicPartitionOffset);
                    await Task.Delay(_options.ConsumerRetryDelay, timeProvider, stoppingToken);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Host is stopping.
        }
        finally
        {
            consumer.Close();
        }
    }

    private async Task ProcessAsync(ConsumeResult<string, string> result, CancellationToken cancellationToken)
    {
        var eventType = result.Message.Headers.GetString(MessageHeaders.EventType);
        if (!Guid.TryParse(result.Message.Headers.GetString(MessageHeaders.MessageId), out var messageId) || eventType is null)
        {
            logger.LogError("Skipping {Topic} [partition {Partition} @ offset {Offset}]: no message-id / event-type header",
                Topic, result.Partition.Value, result.Offset.Value);
            return;
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TDbContext>();

        if (await db.Set<InboxMessage>().AnyAsync(m => m.MessageId == messageId, cancellationToken))
        {
            logger.LogInformation("Skipping duplicate {EventType} {MessageId} (already handled)", eventType, messageId);
            return;
        }

        bool known;
        try
        {
            known = await HandleAsync(eventType, result.Message.Value, scope.ServiceProvider, cancellationToken);
        }
        catch (JsonException ex)
        {
            // A message that can never be read would block the partition forever: record it and move on.
            logger.LogError(ex, "Skipping unreadable {EventType} {MessageId}", eventType, messageId);
            known = false;
        }

        if (!known)
        {
            logger.LogWarning("No handler for {EventType} {MessageId} on {Topic}; skipped", eventType, messageId, Topic);
        }

        db.Set<InboxMessage>().Add(new InboxMessage(messageId, Topic, eventType, timeProvider.GetUtcNow().UtcDateTime));
        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Consumed {EventType} {MessageId} from {Topic} [partition {Partition} @ offset {Offset}] key {Key}",
            eventType, messageId, Topic, result.Partition.Value, result.Offset.Value, result.Message.Key);
    }
}

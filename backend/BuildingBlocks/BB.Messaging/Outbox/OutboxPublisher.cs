using System.Text;
using Confluent.Kafka;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BB.Messaging.Outbox;

/// <summary>
/// Background job: sends the pending OUTBOX_MESSAGES rows to Kafka, oldest first, and marks each one sent once
/// the broker acknowledged it. It runs right after a commit that added rows (<see cref="OutboxSignal"/>), and also
/// every <see cref="KafkaOptions.OutboxPollingInterval"/> to retry failures and pick up rows written by other processes. If Kafka is down the rows simply wait and go out when it is back (at-least-once:
/// a crash between "sent" and "marked" resends the message, which consumers drop by its message id).
/// </summary>
/// <remarks>One instance per service is assumed. Several instances would need row locking (FOR UPDATE SKIP LOCKED).</remarks>
internal sealed class OutboxPublisher<TDbContext>(
    IServiceScopeFactory scopeFactory,
    KafkaProducer producer,
    OutboxSignal signal,
    IOptions<KafkaOptions> options,
    TimeProvider timeProvider,
    ILogger<OutboxPublisher<TDbContext>> logger) : BackgroundService
    where TDbContext : DbContext
{
    private readonly KafkaOptions _options = options.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Outbox publisher started for {DbContext}", typeof(TDbContext).Name);

        while (!stoppingToken.IsCancellationRequested)
        {
            var sent = 0;
            try
            {
                sent = await PublishBatchAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Outbox publishing round failed; retrying");
            }

            // A full batch probably means more are waiting: go again at once.
            if (sent < _options.OutboxBatchSize)
            {
                try
                {
                    await signal.WaitAsync(_options.OutboxPollingInterval, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }

    private async Task<int> PublishBatchAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TDbContext>();

        var pending = await db.Set<OutboxMessage>()
            .Where(m => m.ProcessedAtUtc == null)
            .OrderBy(m => m.Id)
            .Take(_options.OutboxBatchSize)
            .ToListAsync(cancellationToken);

        var sent = 0;
        foreach (var message in pending)
        {
            try
            {
                var result = await producer.Producer.ProduceAsync(message.Topic, ToKafkaMessage(message), cancellationToken);
                message.MarkPublished(timeProvider.GetUtcNow().UtcDateTime);
                sent++;
                logger.LogInformation(
                    "Published {EventType} {MessageId} to {Topic} [partition {Partition} @ offset {Offset}] key {Key}",
                    message.EventType, message.MessageId, result.Topic, result.Partition.Value, result.Offset.Value, message.MessageKey);
            }
            catch (ProduceException<string, string> ex)
            {
                message.MarkFailed(ex.Error.Reason);
                logger.LogWarning("Could not publish {EventType} {MessageId} (attempt {Attempt}): {Reason}",
                    message.EventType, message.MessageId, message.Attempts, ex.Error.Reason);

                // Stop here: sending later messages first would break the per-key order.
                break;
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        return sent;
    }

    private static Message<string, string> ToKafkaMessage(OutboxMessage message) => new()
    {
        Key = message.MessageKey,
        Value = message.Payload,
        Headers = new Headers
        {
            { MessageHeaders.MessageId, Encoding.UTF8.GetBytes(message.MessageId.ToString()) },
            { MessageHeaders.EventType, Encoding.UTF8.GetBytes(message.EventType) },
        },
    };
}

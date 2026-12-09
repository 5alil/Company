using System.Text;
using System.Text.Json;
using BB.Messaging;
using BB.Observability;
using Confluent.Kafka;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Notification.Contracts;
using Notification.Contracts.Events;
using Platform.Notification.Client.Topics;

namespace Platform.Notification.Client.Manifest;

/// <summary>
/// Publishes the service's <see cref="RealtimeTopicManifest"/> to <see cref="RealtimeTopics.Manifests"/> (key = service
/// name, compacted) once at startup, retrying until Kafka takes it. Sent directly rather than through the outbox, like the
/// permissions manifest: it is rebuilt at every start and publishing it twice is harmless.
/// <para>
/// It runs as a <see cref="BackgroundRun"/> (<c>labels.job: realtime-topics-manifest</c>) and sends that trace as the
/// <c>traceparent</c> header.
/// </para>
/// </summary>
internal sealed class RealtimeTopicManifestPublisher(
    RealtimeTopicsRegistry registry,
    KafkaProducer producer,
    TimeProvider timeProvider,
    ILogger<RealtimeTopicManifestPublisher> logger) : BackgroundService
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(10);

    internal const string JobName = "realtime-topics-manifest";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var run = BackgroundRun.Start(logger, JobName);
        var manifest = registry.BuildManifest(timeProvider.GetUtcNow().UtcDateTime);
        var message = new Message<string, string>
        {
            Key = manifest.Service,
            Value = JsonSerializer.Serialize(manifest, MessageHeaders.JsonOptions),
            Headers = new Headers
            {
                { MessageHeaders.MessageId, Encoding.UTF8.GetBytes(Guid.NewGuid().ToString()) },
                { MessageHeaders.EventType, Encoding.UTF8.GetBytes(nameof(RealtimeTopicManifest)) },
            }.AddTraceParent(),
        };

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var result = await producer.Producer.ProduceAsync(RealtimeTopics.Manifests, message, stoppingToken);
                logger.LogInformation("Published the realtime topics of {Service} ({Count} topics, version {Version}) [partition {Partition} @ offset {Offset}]",
                    manifest.Service, manifest.Topics.Count, manifest.Version, result.Partition.Value, result.Offset.Value);
                return;
            }
            catch (ProduceException<string, string> ex)
            {
                logger.LogWarning("Could not publish the realtime topics of {Service}: {Reason}; retrying in {Delay}",
                    manifest.Service, ex.Error.Reason, RetryDelay);
            }

            try
            {
                await Task.Delay(RetryDelay, timeProvider, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }
}

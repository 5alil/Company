using System.Text;
using System.Text.Json;
using AuthZ.Contracts;
using AuthZ.Contracts.Events;
using BB.Messaging;
using BB.Observability;
using Confluent.Kafka;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Platform.Authorization.Client.Manifest;

/// <summary>
/// Publishes the service's <see cref="PermissionsManifest"/> to <c>authz.permission-manifests.v1</c> (key = service name)
/// once at startup, retrying until Kafka takes it. Sent directly rather than through an outbox: the manifest is rebuilt
/// at every start and publishing it twice is harmless.
/// <para>
/// It runs as a <see cref="BackgroundRun"/> (<c>labels.job: permissions-manifest</c>, its own trace) and sends that
/// trace as the <c>traceparent</c> header, so Authorization's consumer of the manifest logs under the same trace id.
/// </para>
/// </summary>
internal sealed class ManifestPublisher(
    PermissionsRegistry registry,
    KafkaProducer producer,
    TimeProvider timeProvider,
    ILogger<ManifestPublisher> logger) : BackgroundService
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(10);

    internal const string JobName = "permissions-manifest";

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
                { MessageHeaders.EventType, Encoding.UTF8.GetBytes(nameof(PermissionsManifest)) },
            }.AddTraceParent(),
        };

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var result = await producer.Producer.ProduceAsync(Topics.PermissionManifests, message, stoppingToken);
                logger.LogInformation("Published the permissions manifest of {Service} ({Count} permissions, version {Version}) [partition {Partition} @ offset {Offset}]",
                    manifest.Service, manifest.Permissions.Count, manifest.Version, result.Partition.Value, result.Offset.Value);
                return;
            }
            catch (ProduceException<string, string> ex)
            {
                logger.LogWarning("Could not publish the permissions manifest of {Service}: {Reason}; retrying in {Delay}",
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

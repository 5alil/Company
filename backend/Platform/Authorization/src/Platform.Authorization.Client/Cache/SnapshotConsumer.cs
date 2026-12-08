using System.Text.Json;
using AuthZ.Contracts;
using AuthZ.Contracts.Events;
using BB.Messaging;
using Confluent.Kafka;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Platform.Authorization.Client.Cache;

/// <summary>
/// Fills <see cref="PermissionCache"/> from the compacted topic <c>authz.effective-permissions.v1</c>.
/// <list type="bullet">
/// <item>Every instance reads <b>every</b> partition from the beginning (assigned, no consumer group, nothing committed):
/// each instance needs every user's snapshot, and compaction keeps the latest one per user.</item>
/// <item>When every partition has reached its end once, the cache is ready (readiness check, enforcement).</item>
/// <item>Then it keeps reading: an access change reaches the cache within about a second, with no new sign-in.</item>
/// </list>
/// If Kafka cannot be reached the cache stays cold and every permission check fails (403): fail closed.
/// <para>
/// Each record is applied inside the trace of its <c>traceparent</c> header (the role change that caused it) and a logger
/// scope with the Kafka fields (<c>labels.kafka_topic</c>, …), like <c>KafkaInboxConsumer</c>
/// (docs/LOGGING-PLAN.md §7). Its error handling is unchanged.
/// </para>
/// </summary>
internal sealed class SnapshotConsumer(
    PermissionCache cache,
    IOptions<KafkaOptions> options,
    TimeProvider timeProvider,
    ILogger<SnapshotConsumer> logger) : BackgroundService
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);

    private readonly KafkaOptions _options = options.Value;

    // Consume() blocks, so the loop gets its own thread instead of holding up the host's start.
    protected override Task ExecuteAsync(CancellationToken stoppingToken) =>
        Task.Factory.StartNew(() => RunAsync(stoppingToken), stoppingToken, TaskCreationOptions.LongRunning, TaskScheduler.Default).Unwrap();

    private async Task RunAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                Consume(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Reading {Topic} failed; starting again in {Delay}", Topics.EffectivePermissions, RetryDelay);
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

    private void Consume(CancellationToken stoppingToken)
    {
        var partitions = GetPartitions();
        var config = new ConsumerConfig
        {
            BootstrapServers = _options.BootstrapServers,
            ClientId = _options.ClientId,
            // Required by the client; never joined (partitions are assigned) and nothing is committed.
            GroupId = $"{_options.ClientId}-permission-cache",
            EnableAutoCommit = false,
            EnableAutoOffsetStore = false,
            AutoOffsetReset = AutoOffsetReset.Earliest,
            EnablePartitionEof = true,
        };

        using var consumer = new ConsumerBuilder<string, string?>(config)
            .SetErrorHandler((_, error) => logger.LogWarning("Kafka consumer ({Topic}): {Reason}", Topics.EffectivePermissions, error.Reason))
            .Build();

        consumer.Assign(partitions.Select(p => new TopicPartitionOffset(Topics.EffectivePermissions, p, Offset.Beginning)));
        var pending = partitions.ToHashSet();
        logger.LogInformation("Reading {Topic} from the beginning ({Count} partitions)", Topics.EffectivePermissions, partitions.Count);

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                var result = consumer.Consume(stoppingToken);
                if (result is null)
                {
                    continue;
                }

                if (result.IsPartitionEOF)
                {
                    if (pending.Remove(result.Partition) && pending.Count == 0 && !cache.IsReady)
                    {
                        cache.MarkReady();
                        logger.LogInformation("Permission cache ready: {Count} users from {Topic}", cache.Count, Topics.EffectivePermissions);
                    }

                    continue;
                }

                Apply(result);
            }
        }
        finally
        {
            consumer.Close();
        }
    }

    private void Apply(ConsumeResult<string, string?> result)
    {
        using var message = MessageTracing.BeginConsume(logger, result, Topics.EffectivePermissions);

        if (!Guid.TryParse(result.Message.Key, out var userId))
        {
            logger.LogWarning("Skipping {Topic} [partition {Partition} @ offset {Offset}]: key is not a user id",
                Topics.EffectivePermissions, result.Partition.Value, result.Offset.Value);
            return;
        }

        if (result.Message.Value is null)
        {
            cache.Remove(userId);
            return;
        }

        try
        {
            var snapshot = JsonSerializer.Deserialize<EffectivePermissionsSnapshot>(result.Message.Value, MessageHeaders.JsonOptions);
            if (snapshot is null || snapshot.UserId != userId)
            {
                throw new JsonException("Empty snapshot, or its user id differs from the key.");
            }

            if (cache.Apply(snapshot) && cache.IsReady)
            {
                logger.LogInformation("Permissions of user {UserId} updated (version {Version}, {Count} permissions)",
                    userId, snapshot.Version, snapshot.Permissions.Count);
            }
        }
        catch (JsonException ex)
        {
            logger.LogError(ex, "Skipping unreadable snapshot of user {UserId} [partition {Partition} @ offset {Offset}]",
                userId, result.Partition.Value, result.Offset.Value);
        }
    }

    private List<Partition> GetPartitions()
    {
        using var admin = new AdminClientBuilder(new AdminClientConfig { BootstrapServers = _options.BootstrapServers }).Build();
        var metadata = admin.GetMetadata(Topics.EffectivePermissions, TimeSpan.FromSeconds(10));
        var topic = metadata.Topics.SingleOrDefault(t => t.Topic == Topics.EffectivePermissions);
        if (topic is null || topic.Error.IsError || topic.Partitions.Count == 0)
        {
            throw new InvalidOperationException(
                $"Topic {Topics.EffectivePermissions} not found ({topic?.Error.Reason ?? "no metadata"}). It is created by docker-compose.kafka.yml.");
        }

        return [.. topic.Partitions.Select(p => new Partition(p.PartitionId))];
    }
}

using Confluent.Kafka;
using Confluent.Kafka.Admin;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BB.Messaging.Inbox;

/// <summary>A consumer group whose lag <see cref="KafkaConsumerLagMonitor"/> reports (<c>AddKafkaConsumerLag</c>).</summary>
public sealed record KafkaLagGroup(Func<IServiceProvider, string?> GroupId);

/// <summary>
/// Measures <c>company.kafka.consumer.lag</c> (round-3 A-08) for the service's consumer groups (each
/// <see cref="KafkaLagGroup"/>; the inbox group of <see cref="KafkaOptions.ConsumerGroupId"/> by default): the latest offset of each partition the group has committed on, minus
/// that committed offset. It asks the brokers from its own admin client every <see cref="Interval"/>, apart from the
/// consumers, so a stuck consumer shows as lag that keeps growing. Every pod reports the same numbers (read them with
/// <c>max by (consumer_group, topic, partition)</c>). Started by <c>AddKafkaConsumer</c>.
/// </summary>
internal sealed class KafkaConsumerLagMonitor(
    IEnumerable<KafkaLagGroup> groupSources,
    IServiceProvider services,
    IOptions<KafkaOptions> options,
    TimeProvider timeProvider,
    ILogger<KafkaConsumerLagMonitor> logger)
    : BackgroundService
{
    internal static readonly TimeSpan Interval = TimeSpan.FromSeconds(30);

    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var groups = groupSources.Select(source => source.GroupId(services))
            .Where(group => !string.IsNullOrWhiteSpace(group))
            .Select(group => group!)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (groups.Count == 0)
        {
            return;
        }

        using var admin = new AdminClientBuilder(new AdminClientConfig().WithPlatformSettings(options.Value))
            .SetErrorHandler((_, error) => logger.LogDebug("Kafka lag monitor: {Reason}", error.Reason))
            .Build();
        var failing = false;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                foreach (var group in groups)
                {
                    await MeasureAsync(admin, group);
                }

                if (failing)
                {
                    logger.LogInformation("Kafka consumer lag is measured again");
                    failing = false;
                }
            }
            catch (KafkaException ex)
            {
                // Once per outage, not every interval: Kafka being away is already logged by the consumers.
                if (!failing)
                {
                    logger.LogWarning("Could not measure the Kafka consumer lag: {Reason}", ex.Error.Reason);
                    failing = true;
                }
            }

            try
            {
                await Task.Delay(Interval, timeProvider, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private static async Task MeasureAsync(IAdminClient admin, string group)
    {
        var committed = (await admin.ListConsumerGroupOffsetsAsync(
                [new ConsumerGroupTopicPartitions(group, null)],
                new ListConsumerGroupOffsetsOptions { RequestTimeout = RequestTimeout }))
            .SelectMany(result => result.Partitions)
            // A partition the group never committed on has no lag to report yet.
            .Where(p => p.Offset.Value >= 0)
            .ToDictionary(p => p.TopicPartition, p => p.Offset.Value);
        if (committed.Count == 0)
        {
            return;
        }

        var latest = await admin.ListOffsetsAsync(
            committed.Keys.Select(tp => new TopicPartitionOffsetSpec { TopicPartition = tp, OffsetSpec = OffsetSpec.Latest() }),
            new ListOffsetsOptions { RequestTimeout = RequestTimeout });
        foreach (var info in latest.ResultInfos)
        {
            var partition = info.TopicPartitionOffsetError;
            if (partition.Error.IsError || !committed.TryGetValue(partition.TopicPartition, out var offset))
            {
                continue;
            }

            MessagingMetrics.RecordLag(group, partition.Topic, partition.Partition.Value, partition.Offset.Value - offset);
        }
    }
}

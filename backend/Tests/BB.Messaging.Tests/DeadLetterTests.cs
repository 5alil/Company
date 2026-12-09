using System.Text;
using BB.Messaging.Inbox;
using BB.Messaging.Tests.Support;
using Confluent.Kafka;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BB.Messaging.Tests;

/// <summary>Round-2 A-03: a message that keeps failing goes to <c>{topic}.dlq</c> so its partition can go on.</summary>
public sealed class DeadLetterTests : IAsyncLifetime
{
    private readonly (IProducer<string, string> Producer, FakeProducer Fake) _producer = FakeProducer.Create();
    private readonly RecordingLogger<FailingConsumer> _logger = new();
    private readonly TestServices _services;

    public DeadLetterTests() => _services = new TestServices(s => s.AddSingleton(new KafkaProducer(_producer.Producer)));

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync() => await _services.DisposeAsync();

    [Fact]
    public async Task Before_the_last_attempt_the_message_is_retried_not_dead_lettered()
    {
        var consumer = Consumer(maxAttempts: 3);
        var message = Message();

        Assert.False(await consumer.HandleMessageAsync(message, attempt: 2, default));
        Assert.False(await consumer.TryDeadLetterAsync(message, attempt: 2, default));

        Assert.Empty(_producer.Fake.Sent);
    }

    [Fact]
    public async Task At_the_last_attempt_the_message_goes_to_the_dead_letter_topic_with_its_headers_and_the_reason()
    {
        var consumer = Consumer(maxAttempts: 3);
        var message = Message();

        Assert.False(await consumer.HandleMessageAsync(message, attempt: 3, default));
        Assert.True(await consumer.TryDeadLetterAsync(message, attempt: 3, default));

        var (topic, sent, _) = Assert.Single(_producer.Fake.Sent);
        Assert.Equal("inventory.warehouses.v1.dlq", topic);
        Assert.Equal(message.Message.Key, sent.Key);
        Assert.Equal(message.Message.Value, sent.Value);
        Assert.Equal(message.Message.Headers.GetString(MessageHeaders.MessageId), sent.Headers.GetString(MessageHeaders.MessageId));
        Assert.Equal("test-group", sent.Headers.GetString(MessageHeaders.DeadLetterConsumerGroup));
        Assert.Equal("3", sent.Headers.GetString(MessageHeaders.DeadLetterAttempts));
        Assert.Equal("inventory.warehouses.v1/2/7", sent.Headers.GetString(MessageHeaders.DeadLetterSource));
        Assert.Contains("InvalidOperationException: bad payload", sent.Headers.GetString(MessageHeaders.DeadLetterError));
        Assert.Contains(_logger.Entries, e => e.Level == LogLevel.Error && e.Message.StartsWith("Dead-lettered WarehouseUpdated", StringComparison.Ordinal));
        // Not handled: no inbox row, so a replay from the dead-letter topic is handled normally.
        await using var scope = _services.Provider.CreateAsyncScope();
        Assert.False(await scope.ServiceProvider.GetRequiredService<TestDbContext>().Set<InboxMessage>().AnyAsync());
    }

    [Fact]
    public async Task While_the_database_does_not_answer_the_message_is_never_dead_lettered()
    {
        var consumer = Consumer(maxAttempts: 3, databaseAnswers: false);
        var message = Message();

        Assert.False(await consumer.HandleMessageAsync(message, attempt: 50, default));
        Assert.False(await consumer.TryDeadLetterAsync(message, attempt: 50, default));

        Assert.Empty(_producer.Fake.Sent);
    }

    [Fact]
    public async Task When_the_dead_letter_send_fails_the_message_is_retried()
    {
        var consumer = Consumer(maxAttempts: 1);
        _producer.Fake.Fail = new ProduceException<string, string>(new Error(ErrorCode.Local_MsgTimedOut), new DeliveryResult<string, string>());

        Assert.False(await consumer.HandleMessageAsync(Message(), attempt: 1, default));
        Assert.False(await consumer.TryDeadLetterAsync(Message(), attempt: 1, default));
    }

    [Fact]
    public async Task Zero_max_attempts_never_dead_letters()
    {
        var consumer = Consumer(maxAttempts: 0);

        Assert.False(await consumer.TryDeadLetterAsync(Message(), attempt: 1_000, default));

        Assert.Empty(_producer.Fake.Sent);
    }

    private FailingConsumer Consumer(int maxAttempts, bool databaseAnswers = true) =>
        new(_services.ScopeFactory, _logger, maxAttempts, databaseAnswers);

    private static ConsumeResult<string, string> Message() => new()
    {
        Topic = FailingConsumer.TopicName,
        Partition = new Partition(2),
        Offset = new Offset(7),
        Message = new Message<string, string>
        {
            Key = "warehouse-1",
            Value = "{\"id\":1}",
            Headers = new Headers
            {
                { MessageHeaders.MessageId, Encoding.UTF8.GetBytes(Guid.NewGuid().ToString()) },
                { MessageHeaders.EventType, Encoding.UTF8.GetBytes("WarehouseUpdated") },
            },
        },
    };

    internal sealed class FailingConsumer(IServiceScopeFactory scopeFactory, ILogger logger, int maxAttempts, bool databaseAnswers)
        : KafkaInboxConsumer<TestDbContext>(
            scopeFactory,
            Options.Create(new KafkaOptions { BootstrapServers = "localhost:9092", ConsumerGroupId = "test-group", ConsumerMaxAttempts = maxAttempts }),
            TimeProvider.System,
            logger)
    {
        public const string TopicName = "inventory.warehouses.v1";

        protected override string Topic => TopicName;

        protected override Task<bool> HandleAsync(string eventType, string payload, IServiceProvider services, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("bad payload");

        internal override Task<bool> DatabaseAnswersAsync(IServiceProvider services, CancellationToken cancellationToken) =>
            databaseAnswers ? base.DatabaseAnswersAsync(services, cancellationToken) : Task.FromResult(false);
    }
}

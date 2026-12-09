using System.Collections.Immutable;
using System.Diagnostics;
using System.Reflection;
using BB.Application.Messaging;
using BB.Messaging.Inbox;
using BB.Messaging.Outbox;
using Confluent.Kafka;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BB.Messaging.Tests.Support;

/// <summary>A service's DbContext with the shared outbox and inbox tables (SQLite in memory).</summary>
public sealed class TestDbContext(DbContextOptions<TestDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfiguration(new OutboxMessageConfiguration());
        modelBuilder.ApplyConfiguration(new OutboxLockConfiguration());
        modelBuilder.ApplyConfiguration(new InboxMessageConfiguration());
    }
}

/// <summary>An event a handler enqueues on to the next hop.</summary>
public sealed record WarehouseCopied(Guid WarehouseId);

/// <summary>The services a consumer or the publisher needs: a DbContext on one open SQLite connection, and the outbox.</summary>
internal sealed class TestServices : IAsyncDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    /// <param name="configure">More services, e.g. a <see cref="KafkaProducer"/> for the dead-letter tests.</param>
    public TestServices(Action<IServiceCollection>? configure = null)
    {
        _connection.Open();
        var services = new ServiceCollection();
        services.AddDbContext<TestDbContext>(options => options.UseSqlite(_connection));
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<IOutbox, EfOutbox<TestDbContext>>();
        configure?.Invoke(services);
        Provider = services.BuildServiceProvider();

        using var scope = Provider.CreateScope();
        scope.ServiceProvider.GetRequiredService<TestDbContext>().Database.EnsureCreated();
    }

    public ServiceProvider Provider { get; }

    public IServiceScopeFactory ScopeFactory => Provider.GetRequiredService<IServiceScopeFactory>();

    public async Task<List<OutboxMessage>> OutboxAsync()
    {
        await using var scope = Provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<TestDbContext>().Set<OutboxMessage>().AsNoTracking().OrderBy(m => m.Id).ToListAsync();
    }

    public async Task AddAsync(params OutboxMessage[] messages)
    {
        await using var scope = Provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TestDbContext>();
        db.Set<OutboxMessage>().AddRange(messages);
        await db.SaveChangesAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await Provider.DisposeAsync();
        await _connection.DisposeAsync();
    }
}

/// <summary>One log call as a provider would see it: level, message, exception, the active scopes and the trace.</summary>
public sealed record LogEntry(
    LogLevel Level,
    string Message,
    Exception? Exception,
    IReadOnlyDictionary<string, object?> Scope,
    IReadOnlyDictionary<string, object?> State,
    string? TraceId)
{
    public string? ScopeValue(string key) => Scope.TryGetValue(key, out var value) ? value?.ToString() : null;
}

/// <summary>An <see cref="ILogger{T}"/> that keeps every entry with its scopes and <see cref="Activity.Current"/>.</summary>
public sealed class RecordingLogger<T> : ILogger<T>
{
    private readonly AsyncLocal<ImmutableStack<IReadOnlyList<KeyValuePair<string, object?>>>> _scopes = new();
    private readonly List<LogEntry> _entries = [];

    public IReadOnlyList<LogEntry> Entries
    {
        get
        {
            lock (_entries)
            {
                return [.. _entries];
            }
        }
    }

    public IReadOnlyList<LogEntry> Errors => Entries.Where(e => e.Level == LogLevel.Error).ToList();

    public IDisposable BeginScope<TState>(TState state)
        where TState : notnull
    {
        var values = state is IEnumerable<KeyValuePair<string, object>> pairs
            ? pairs.Select(p => new KeyValuePair<string, object?>(p.Key, p.Value)).ToList()
            : [new KeyValuePair<string, object?>("Scope", state)];
        var previous = _scopes.Value ?? [];
        _scopes.Value = previous.Push(values);
        return new Pop(() => _scopes.Value = previous);
    }

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        var scope = new Dictionary<string, object?>();
        foreach (var values in (_scopes.Value ?? []).Reverse())
        {
            foreach (var (key, value) in values)
            {
                scope[key] = value;
            }
        }

        var properties = state is IEnumerable<KeyValuePair<string, object?>> pairs
            ? pairs.ToDictionary(p => p.Key, p => p.Value)
            : [];
        var activity = Activity.Current;
        lock (_entries)
        {
            _entries.Add(new LogEntry(logLevel, formatter(state, exception), exception, scope, properties,
                activity is { IdFormat: ActivityIdFormat.W3C } ? activity.TraceId.ToHexString() : null));
        }
    }

    private sealed class Pop(Action pop) : IDisposable
    {
        public void Dispose() => pop();
    }
}

/// <summary>
/// An <see cref="IProducer{TKey,TValue}"/> without a broker: keeps what is produced, and the trace current at that
/// moment. <see cref="Fail"/> makes the next sends throw.
/// </summary>
public class FakeProducer : DispatchProxy
{
    public List<(string Topic, Message<string, string> Message, string? TraceId)> Sent { get; } = [];

    public Exception? Fail { get; set; }

    /// <summary>How long each send takes, so two publishers' rounds overlap in the outbox-lock tests.</summary>
    public TimeSpan Delay { get; set; }

    public static (IProducer<string, string> Producer, FakeProducer Fake) Create()
    {
        var producer = Create<IProducer<string, string>, FakeProducer>();
        return (producer, (FakeProducer)(object)producer);
    }

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        switch (targetMethod?.Name)
        {
            case nameof(IProducer<string, string>.ProduceAsync) when args is [string topic, Message<string, string> message, ..]:
                if (Fail is not null)
                {
                    return Task.FromException<DeliveryResult<string, string>>(Fail);
                }

                return SendAsync(topic, message, Activity.Current?.TraceId.ToHexString());
            case nameof(IProducer<string, string>.Flush):
                return 0;
            case nameof(IDisposable.Dispose):
                return null;
            default:
                throw new NotSupportedException(targetMethod?.Name);
        }
    }

    private async Task<DeliveryResult<string, string>> SendAsync(string topic, Message<string, string> message, string? traceId)
    {
        if (Delay > TimeSpan.Zero)
        {
            await Task.Delay(Delay);
        }

        int offset;
        lock (Sent)
        {
            Sent.Add((topic, message, traceId));
            offset = Sent.Count - 1;
        }

        return new DeliveryResult<string, string>
        {
            Topic = topic,
            Partition = new Partition(0),
            Offset = new Offset(offset),
            Message = message,
            Status = PersistenceStatus.Persisted,
        };
    }
}

/// <summary>Traces as a caller would send them.</summary>
public static class Traces
{
    public const string TraceId = "4bf92f3577b34da6a3ce929d0e0e4736";
    public const string SpanId = "00f067aa0ba902b7";
    public const string TraceParent = $"00-{TraceId}-{SpanId}-01";

    /// <summary>Starts an activity that continues <see cref="TraceParent"/>, as ASP.NET Core does for a request.</summary>
    public static Activity StartRequest()
    {
        var activity = new Activity("request");
        activity.SetParentId(TraceParent);
        return activity.Start();
    }

    public static string TraceIdOf(string traceParent) => traceParent.Split('-')[1];

    public static string SpanIdOf(string traceParent) => traceParent.Split('-')[2];
}

using System.Collections.Concurrent;
using BB.Application.Caching;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ZiggyCreatures.Caching.Fusion;

namespace BB.Caching.Tests.Support;

/// <summary>One "pod": a host with <c>AddPlatformCaching</c>, its own memory (L1), Redis from the connection string.</summary>
internal sealed class CacheHost : IAsyncDisposable
{
    private readonly IHost _host;

    private CacheHost(IHost host, CapturingLoggerProvider logs)
    {
        _host = host;
        Logs = logs;
    }

    public CapturingLoggerProvider Logs { get; }

    public IServiceProvider Services => _host.Services;

    public HybridCache Cache => Services.GetRequiredService<HybridCache>();

    public ICacheInvalidator Invalidator => Services.GetRequiredService<ICacheInvalidator>();

    public IFusionCache Fusion => Services.GetRequiredService<IFusionCache>();

    public static async Task<CacheHost> StartAsync(
        string redisConnectionString,
        string serviceName = "inventory",
        IDictionary<string, string?>? settings = null,
        string environment = "Development")
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            EnvironmentName = environment,
            DisableDefaults = true,
        });
        var logs = new CapturingLoggerProvider();
        builder.Logging.ClearProviders().AddProvider(logs).SetMinimumLevel(LogLevel.Debug);
        var configuration = new Dictionary<string, string?>
        {
            ["Redis:Environment"] = "dev",
            ["Redis:Cache:ConnectionString"] = redisConnectionString,
            ["Redis:Coordination:ConnectionString"] = redisConnectionString,
        };
        foreach (var (key, value) in settings ?? new Dictionary<string, string?>())
        {
            configuration[key] = value;
        }

        builder.Configuration.AddInMemoryCollection(configuration);
        builder.Services.AddPlatformCaching(builder.Configuration, serviceName);

        var host = builder.Build();
        await host.StartAsync();
        return new CacheHost(host, logs);
    }

    public async ValueTask DisposeAsync()
    {
        await _host.StopAsync();
        _host.Dispose();
    }
}

/// <summary>Stands in for Oracle: values by key, and how often each was read.</summary>
internal sealed class FakeSource
{
    private readonly ConcurrentDictionary<string, string> _values = new();
    private readonly ConcurrentDictionary<string, int> _reads = new();

    public Exception? Fail { get; set; }

    public void Set(string key, string value) => _values[key] = value;

    public int Reads(string key) => _reads.GetValueOrDefault(key);

    public ValueTask<string> ReadAsync(string key)
    {
        _reads.AddOrUpdate(key, 1, (_, count) => count + 1);
        if (Fail is { } failure)
        {
            throw failure;
        }

        return ValueTask.FromResult(_values.GetValueOrDefault(key, "missing"));
    }
}

internal static class CacheExtensions
{
    /// <summary>A cached read through <paramref name="source"/>, the way a read store decorator does it.</summary>
    public static ValueTask<string> ReadAsync(this HybridCache cache, FakeSource source, string key, params string[] tags) =>
        cache.GetOrCreateAsync(key, (source, key), static (state, _) => state.source.ReadAsync(state.key), tags: tags);
}

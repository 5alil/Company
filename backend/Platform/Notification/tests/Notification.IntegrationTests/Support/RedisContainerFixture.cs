using StackExchange.Redis;
using Testcontainers.Redis;

namespace Notification.IntegrationTests.Support;

/// <summary>A throw-away Valkey (the development image) shared by the tests of one collection. Needs Docker.</summary>
public sealed class RedisContainerFixture : IAsyncLifetime
{
    public const string Image = "valkey/valkey:9.2.2-alpine";

    private readonly RedisContainer _container = new RedisBuilder(Image).Build();

    public string ConnectionString => _container.GetConnectionString();

    public IConnectionMultiplexer Admin { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        Admin = await ConnectionMultiplexer.ConnectAsync(ConnectionString + ",allowAdmin=true");
    }

    public async Task DisposeAsync()
    {
        await Admin.DisposeAsync();
        await _container.DisposeAsync();
    }

    /// <summary>Active pub/sub channels matching <paramref name="pattern"/>.</summary>
    public async Task<IReadOnlyList<string>> ChannelsAsync(string pattern)
    {
        var channels = (RedisResult[])(await Admin.GetDatabase().ExecuteAsync("PUBSUB", "CHANNELS", pattern))!;
        return [.. channels.Select(channel => (string)channel!)];
    }
}

[CollectionDefinition(Name)]
public sealed class RedisCollection : ICollectionFixture<RedisContainerFixture>
{
    public const string Name = "redis";
}

internal static class Eventually
{
    /// <summary>Polls <paramref name="condition"/> until it holds or <paramref name="timeout"/> passes.</summary>
    public static async Task<bool> TrueAsync(Func<bool> condition, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            if (condition())
            {
                return true;
            }

            await Task.Delay(25);
        }

        return condition();
    }
}

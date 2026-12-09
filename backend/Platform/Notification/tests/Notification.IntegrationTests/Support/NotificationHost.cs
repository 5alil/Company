using AuthZ.Contracts.Events;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Notification.Api;
using Notification.Api.Backplane;
using Notification.Api.Messaging;
using Notification.Api.Topics;
using Notification.Contracts.Events;
using Platform.Authorization.Client.Cache;

namespace Notification.IntegrationTests.Support;

/// <summary>
/// One Notification "pod": the real composition (<see cref="NotificationServiceExtensions"/>) on Kestrel at a free local
/// port, with Redis from the connection string. Differences from production: tokens are checked against
/// <see cref="TestTokens.Key"/> instead of Identity, the Kafka consumers do not run (tests fill the permission cache and
/// the topic catalog, and call the <see cref="RealtimeDispatcher"/> as the consumer would), and a <c>/probe</c> endpoint
/// that needs a token stands for any endpoint outside <c>/hubs/</c>.
/// </summary>
internal sealed class NotificationHost : IAsyncDisposable
{
    public const string WarehousesTopic = "inventory.warehouses";
    public const string View = "Inventory.Warehouses.View";
    public const string Manage = "Inventory.Warehouses.Manage";

    private static readonly HashSet<string> KafkaConsumers = ["SnapshotConsumer", "RealtimeChangesConsumer", "RealtimeTopicManifestsConsumer"];

    private readonly WebApplication _app;

    private NotificationHost(WebApplication app, string address)
    {
        _app = app;
        Address = address;
    }

    public string Address { get; }

    public IServiceProvider Services => _app.Services;

    public RealtimeTopicCatalog Catalog => Services.GetRequiredService<RealtimeTopicCatalog>();

    public PermissionCache Permissions => Services.GetRequiredService<PermissionCache>();

    public RealtimeDispatcher Dispatcher => Services.GetRequiredService<RealtimeDispatcher>();

    public BackplaneResync Resync => Services.GetRequiredService<BackplaneResync>();

    public string HubUrl => Address + "/hubs/notification";

    /// <param name="ready">Fill the permission cache and topic catalog as if Kafka had been read (the default).</param>
    public static async Task<NotificationHost> StartAsync(string redisConnectionString, bool ready = true, IDictionary<string, string?>? settings = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        var configuration = new Dictionary<string, string?>
        {
            ["Kafka:BootstrapServers"] = "localhost:1",
            ["Authentication:Authority"] = TestTokens.Issuer,
            ["Authentication:RequireHttpsMetadata"] = "false",
            ["Authentication:ClockSkew"] = "00:00:00",
            ["Redis:Environment"] = "dev",
            ["Redis:Cache:ConnectionString"] = redisConnectionString,
            ["Redis:Coordination:ConnectionString"] = redisConnectionString,
            ["Notification:ResyncDelay"] = "00:00:00.100",
        };
        foreach (var (key, value) in settings ?? new Dictionary<string, string?>())
        {
            configuration[key] = value;
        }

        builder.Configuration.AddInMemoryCollection(configuration);
        builder.Services.AddNotificationService(builder.Configuration);

        foreach (var consumer in builder.Services.Where(d => d.ServiceType == typeof(IHostedService) && KafkaConsumers.Contains(d.ImplementationType?.Name ?? "")).ToList())
        {
            builder.Services.Remove(consumer);
        }

        builder.Services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, jwt =>
        {
            var openIdConfiguration = new OpenIdConnectConfiguration { Issuer = TestTokens.Issuer };
            openIdConfiguration.SigningKeys.Add(TestTokens.Key);
            jwt.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(openIdConfiguration);
            jwt.TokenValidationParameters.IssuerSigningKey = TestTokens.Key;
            jwt.TokenValidationParameters.ValidIssuer = TestTokens.Issuer;
        });

        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapNotificationEndpoints();
        app.MapGet("/probe", (HttpContext context) => TypedResults.Ok(context.User.FindFirst("sub")?.Value));

        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        var host = new NotificationHost(app, address);
        if (ready)
        {
            host.MarkReady();
        }

        return host;
    }

    /// <summary>The Inventory manifest arrived and both topics were read to their end.</summary>
    public void MarkReady()
    {
        Catalog.Apply(new RealtimeTopicManifest("inventory", "test", [new RealtimeTopicDefinition(WarehousesTopic, [View, Manage])], DateTime.UtcNow));
        Catalog.MarkReady();
        Permissions.MarkReady();
        // What the snapshot consumer does when it reaches the end of the topic (round-2 A-06: readiness wants it fresh).
        Permissions.MarkCaughtUp(DateTimeOffset.UtcNow);
    }

    /// <summary>A user with <paramref name="permissions"/> in the permission cache.</summary>
    public Guid User(params string[] permissions)
    {
        var id = Guid.NewGuid();
        Grant(id, permissions);
        return id;
    }

    public void Grant(Guid userId, params string[] permissions) =>
        Permissions.Apply(new EffectivePermissionsSnapshot(userId, permissions, Permissions.GetVersion(userId) + 1, DateTime.UtcNow));

    public static RealtimeChange Change(string? entityId = "6f0c", Guid? userId = null, DateTimeOffset? occurredAt = null) =>
        new(WarehousesTopic, "Warehouse", entityId, "Updated", userId, occurredAt ?? DateTimeOffset.UtcNow);

    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
    }
}

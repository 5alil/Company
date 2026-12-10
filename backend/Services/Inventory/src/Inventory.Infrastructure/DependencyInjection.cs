using BB.Caching;
using BB.Infrastructure.Idempotency;
using BB.Infrastructure.Persistence;
using BB.Messaging;
using BB.Messaging.Outbox;
using Inventory.Application.Abstractions;
using Inventory.Application.Features.Warehouses.Queries;
using Inventory.Domain.Warehouses;
using Inventory.Infrastructure.Caching;
using Inventory.Infrastructure.Persistence;
using Inventory.Infrastructure.Persistence.ReadModels;
using Inventory.Infrastructure.Persistence.Repositories;
using Inventory.Infrastructure.Time;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Platform.Audit.Client;
using Platform.Audit.Client.Capture;

namespace Inventory.Infrastructure;

/// <summary>Registers the Inventory infrastructure services (Oracle persistence, repositories, cached reads, clock, Kafka outbox, audit).</summary>
public static class DependencyInjection
{
    public const string ConnectionStringName = "InventoryDb";

    public static IServiceCollection AddInventoryInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetPlatformConnectionString(ConnectionStringName);
        var database = configuration.GetDatabaseOptions();

        // Readiness fails while this pod cannot reach Oracle (round-2 A-06).
        services.AddPlatformDatabaseReadiness<InventoryDbContext>(configuration);
        services.AddDbContext<InventoryDbContext>((sp, options) => options
            .UseOracle(connectionString, oracle =>
            {
                oracle.MigrationsHistoryTable("__EFMigrationsHistory", InventoryDbContext.Schema);
                oracle.CommandTimeout(database.CommandTimeoutSeconds());
                oracle.UseOracleSQLCompatibility(OracleSQLCompatibility.DatabaseVersion23);
            })
            // Audit entries of changed warehouses go into the outbox of the same save (before the outbox interceptor looks
            // for new rows); a commit that adds outbox rows wakes the Kafka publisher immediately.
            .AddInterceptors(sp.GetRequiredService<AuditSaveChangesInterceptor>(), sp.GetRequiredService<OutboxSaveChangesInterceptor>()));

        services.AddIdempotencyStore<InventoryDbContext>(configuration);
        services.AddScoped<IWarehouseRepository, WarehouseRepository>();
        // Reads go through the cache (L1 memory, L2 Redis, backplane); Oracle is the keyed "source" behind it.
        services.AddKeyedScoped<IWarehouseReadStore, WarehouseReadStore>(CachedWarehouseReadStore.SourceKey);
        services.AddScoped<IWarehouseReadStore, CachedWarehouseReadStore>();
        services.AddPlatformCaching(configuration, serviceName: "inventory");
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddSingleton<IClock, SystemClock>();

        // Warehouse events: written to OUTBOX_MESSAGES by the handlers, sent to Kafka by a background publisher.
        services.AddKafkaMessaging(configuration);
        services.AddKafkaOutbox<InventoryDbContext>();

        // Changes of warehouses → audit.entries.v1, through the outbox (docs/AUDIT-PLAN.md §5).
        services.AddPlatformAudit(configuration, serviceName: "Inventory");
        return services;
    }
}

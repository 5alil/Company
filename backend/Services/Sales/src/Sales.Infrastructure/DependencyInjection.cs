using BB.Caching;
using BB.Infrastructure.Idempotency;
using BB.Infrastructure.Persistence;
using BB.Messaging;
using BB.Messaging.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Platform.Audit.Client;
using Platform.Audit.Client.Capture;
using Sales.Application.Abstractions;
using Sales.Application.Features.Customers.Queries;
using Sales.Application.Features.Warehouses.Queries;
using Sales.Domain.Customers;
using Sales.Domain.Warehouses;
using Sales.Infrastructure.Caching;
using Sales.Infrastructure.Messaging.Consumers;
using Sales.Infrastructure.Persistence;
using Sales.Infrastructure.Persistence.ReadModels;
using Sales.Infrastructure.Persistence.Repositories;
using Sales.Infrastructure.Time;

namespace Sales.Infrastructure;

/// <summary>
/// Registers the Sales infrastructure services (Oracle persistence, repositories, cached reads, clock, Kafka consumers, and the outbox
/// that carries audit entries).
/// </summary>
public static class DependencyInjection
{
    public const string ConnectionStringName = "SalesDb";

    public static IServiceCollection AddSalesInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetPlatformConnectionString(ConnectionStringName);
        var database = configuration.GetDatabaseOptions();

        // Readiness fails while this pod cannot reach Oracle (round-2 A-06).
        services.AddPlatformDatabaseReadiness<SalesDbContext>(configuration);
        services.AddDbContext<SalesDbContext>((sp, options) => options
            .UseOracle(connectionString, oracle =>
            {
                oracle.MigrationsHistoryTable("__EFMigrationsHistory", SalesDbContext.Schema);
                oracle.CommandTimeout(database.CommandTimeoutSeconds());
                oracle.UseOracleSQLCompatibility(OracleSQLCompatibility.DatabaseVersion23);
            })
            // Audit entries of changed customers go into the outbox of the same save (before the outbox interceptor looks
            // for new rows); a commit that adds outbox rows wakes the Kafka publisher immediately.
            .AddInterceptors(sp.GetRequiredService<AuditSaveChangesInterceptor>(), sp.GetRequiredService<OutboxSaveChangesInterceptor>()));

        services.AddIdempotencyStore<SalesDbContext>(configuration);
        services.AddScoped<ICustomerRepository, CustomerRepository>();
        // A customer by id goes through the cache (round-3 item 4); lists go to Oracle, on indexes.
        services.AddKeyedScoped<ICustomerReadStore, CustomerReadStore>(CachedCustomerReadStore.SourceKey);
        services.AddScoped<ICustomerReadStore, CachedCustomerReadStore>();
        services.AddScoped<IWarehouseRepository, WarehouseRepository>();
        // The warehouse list goes through the cache (L1 memory, L2 Redis, backplane); Oracle is the keyed "source" behind it.
        services.AddKeyedScoped<IWarehouseReadStore, WarehouseReadStore>(CachedWarehouseReadStore.SourceKey);
        services.AddScoped<IWarehouseReadStore, CachedWarehouseReadStore>();
        services.AddPlatformCaching(configuration, serviceName: "sales");
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddSingleton<IClock, SystemClock>();

        // Inventory's warehouse events (topic inventory.warehouses.v1) → SALES.WAREHOUSES.
        services.AddKafkaMessaging(configuration);
        services.AddKafkaConsumer<InventoryWarehouseEventsConsumer>();

        // Changes of customers → audit.entries.v1, through Sales' own outbox (docs/AUDIT-PLAN.md §5).
        services.AddKafkaOutbox<SalesDbContext>();
        services.AddPlatformAudit(configuration, serviceName: "Sales");
        return services;
    }
}

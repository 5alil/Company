using BB.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Sales.Application.Abstractions;
using Sales.Application.Features.Customers.Queries;
using Sales.Application.Features.Warehouses.Queries;
using Sales.Domain.Customers;
using Sales.Domain.Warehouses;
using Sales.Infrastructure.Messaging.Consumers;
using Sales.Infrastructure.Persistence;
using Sales.Infrastructure.Persistence.ReadModels;
using Sales.Infrastructure.Persistence.Repositories;
using Sales.Infrastructure.Time;

namespace Sales.Infrastructure;

/// <summary>Registers the Sales infrastructure services (Oracle persistence, repositories, clock, Kafka consumers).</summary>
public static class DependencyInjection
{
    public const string ConnectionStringName = "SalesDb";

    public static IServiceCollection AddSalesInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName)
            ?? throw new InvalidOperationException($"Connection string '{ConnectionStringName}' is not configured.");

        services.AddDbContext<SalesDbContext>(options =>
            options.UseOracle(connectionString, oracle =>
            {
                oracle.MigrationsHistoryTable("__EFMigrationsHistory", SalesDbContext.Schema);
                oracle.UseOracleSQLCompatibility(OracleSQLCompatibility.DatabaseVersion23);
            }));

        services.AddScoped<ICustomerRepository, CustomerRepository>();
        services.AddScoped<ICustomerReadStore, CustomerReadStore>();
        services.AddScoped<IWarehouseRepository, WarehouseRepository>();
        services.AddScoped<IWarehouseReadStore, WarehouseReadStore>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddSingleton<IClock, SystemClock>();

        // Inventory's warehouse events (topic inventory.warehouses.v1) → SALES.WAREHOUSES.
        services.AddKafkaMessaging(configuration);
        services.AddKafkaConsumer<InventoryWarehouseEventsConsumer>();
        return services;
    }
}

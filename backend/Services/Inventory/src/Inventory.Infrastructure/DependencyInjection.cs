using Inventory.Application.Abstractions;
using Inventory.Application.Features.Warehouses.Queries;
using Inventory.Domain.Warehouses;
using Inventory.Infrastructure.Persistence;
using Inventory.Infrastructure.Persistence.ReadModels;
using Inventory.Infrastructure.Persistence.Repositories;
using Inventory.Infrastructure.Time;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Inventory.Infrastructure;

/// <summary>Registers the Inventory infrastructure services (Oracle persistence, repositories, clock).</summary>
public static class DependencyInjection
{
    public const string ConnectionStringName = "InventoryDb";

    public static IServiceCollection AddInventoryInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName)
            ?? throw new InvalidOperationException($"Connection string '{ConnectionStringName}' is not configured.");

        services.AddDbContext<InventoryDbContext>(options =>
            options.UseOracle(connectionString, oracle =>
            {
                oracle.MigrationsHistoryTable("__EFMigrationsHistory", InventoryDbContext.Schema);
                oracle.UseOracleSQLCompatibility(OracleSQLCompatibility.DatabaseVersion23);
            }));

        services.AddScoped<IWarehouseRepository, WarehouseRepository>();
        services.AddScoped<IWarehouseReadStore, WarehouseReadStore>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddSingleton<IClock, SystemClock>();
        return services;
    }
}

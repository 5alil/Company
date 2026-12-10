using BB.Infrastructure.Idempotency;
using BB.Messaging.Outbox;
using Inventory.Domain.Warehouses;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Infrastructure.Persistence;

/// <summary>EF Core DbContext of the Inventory service. Every table lives in the INVENTORY schema.</summary>
public sealed class InventoryDbContext(DbContextOptions<InventoryDbContext> options) : DbContext(options)
{
    public const string Schema = "INVENTORY";

    public DbSet<Warehouse> Warehouses => Set<Warehouse>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(InventoryDbContext).Assembly);

        // OUTBOX_MESSAGES: integration events waiting to be sent to Kafka (BB.Messaging).
        modelBuilder.ApplyConfiguration(new OutboxMessageConfiguration());
        modelBuilder.ApplyConfiguration(new OutboxLockConfiguration());
        // Idempotency-Key requests (round-3 B-03, BB.Web WithIdempotency).
        modelBuilder.ApplyConfiguration(new IdempotencyRecordConfiguration());
    }
}

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sales.Domain.Warehouses;

namespace Sales.Infrastructure.Persistence.Configurations;

/// <summary>Maps Sales' warehouse copies to SALES.WAREHOUSES (filled from Inventory's Kafka events only).</summary>
internal sealed class WarehouseConfiguration : IEntityTypeConfiguration<Warehouse>
{
    public void Configure(EntityTypeBuilder<Warehouse> builder)
    {
        builder.ToTable("WAREHOUSES");

        builder.HasKey(w => w.Id).HasName("PK_WAREHOUSES");
        builder.Property(w => w.Id)
            .HasColumnName("ID")
            .HasConversion(id => id.Value, value => new WarehouseId(value))
            .ValueGeneratedNever();

        // Lengths match Inventory's limits; no unique index on CODE: Inventory guarantees it, and a rename can
        // arrive here before the event that freed the old code.
        builder.Property(w => w.Code).HasColumnName("CODE").HasMaxLength(20).IsRequired();
        builder.Property(w => w.Name).HasColumnName("NAME").HasMaxLength(200).IsRequired();
        builder.Property(w => w.Location).HasColumnName("LOCATION").HasMaxLength(200).IsRequired();
        builder.Property(w => w.IsActive).HasColumnName("IS_ACTIVE");

        builder.Property(w => w.LastEventAtUtc).HasColumnName("LAST_EVENT_AT_UTC")
            .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
        builder.Property(w => w.SyncedAtUtc).HasColumnName("SYNCED_AT_UTC")
            .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

        builder.Ignore(w => w.DomainEvents);
    }
}

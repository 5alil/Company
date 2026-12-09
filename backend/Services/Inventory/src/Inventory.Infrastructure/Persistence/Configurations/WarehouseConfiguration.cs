using Inventory.Domain.Warehouses;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Audit.Client.Configuration;

namespace Inventory.Infrastructure.Persistence.Configurations;

/// <summary>Maps the Warehouse aggregate to INVENTORY.WAREHOUSES (upper-case names: Oracle's unquoted convention). Audited.</summary>
internal sealed class WarehouseConfiguration : IEntityTypeConfiguration<Warehouse>
{
    public void Configure(EntityTypeBuilder<Warehouse> builder)
    {
        builder.ToTable("WAREHOUSES");
        builder.IsAuditable(label: w => w.Name);

        builder.HasKey(w => w.Id).HasName("PK_WAREHOUSES");
        builder.Property(w => w.Id)
            .HasColumnName("ID")
            .HasConversion(id => id.Value, value => new WarehouseId(value))
            .ValueGeneratedNever();

        builder.Property(w => w.Code).HasColumnName("CODE").HasMaxLength(WarehouseErrors.CodeMaxLength).IsRequired();
        // The handlers check uniqueness first (friendly 409); the index is the guarantee under concurrent writes.
        builder.HasIndex(w => w.Code).IsUnique().HasDatabaseName("UX_WAREHOUSES_CODE");

        builder.Property(w => w.Name).HasColumnName("NAME").HasMaxLength(WarehouseErrors.NameMaxLength).IsRequired();
        builder.Property(w => w.Location).HasColumnName("LOCATION").HasMaxLength(WarehouseErrors.LocationMaxLength).IsRequired();

        // Oracle TIMESTAMP has no time zone: values are stored as UTC and marked as UTC when read back.
        builder.Property(w => w.CreatedAtUtc).HasColumnName("CREATED_AT_UTC")
            .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
        builder.Property(w => w.UpdatedAtUtc).HasColumnName("UPDATED_AT_UTC")
            .HasConversion(v => v, v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v)
            .IsNotAudited(); // the audit record has its own time
        // Optimistic concurrency (round-2 B-01): the UPDATE only matches while the row has the version that was read.
        builder.Property(w => w.Version).HasColumnName("ROW_VERSION").IsConcurrencyToken().IsNotAudited();

        builder.Ignore(w => w.DomainEvents);
    }
}

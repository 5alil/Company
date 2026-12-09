using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BB.Messaging.Outbox;

/// <summary>
/// Maps <see cref="OutboxLock"/> to OUTBOX_LOCK in the DbContext's default schema and seeds its one row. Every DbContext
/// that applies <see cref="OutboxMessageConfiguration"/> applies this too.
/// </summary>
public sealed class OutboxLockConfiguration : IEntityTypeConfiguration<OutboxLock>
{
    public const string TableName = "OUTBOX_LOCK";

    public void Configure(EntityTypeBuilder<OutboxLock> builder)
    {
        builder.ToTable(TableName);
        builder.HasKey(l => l.Id).HasName("PK_OUTBOX_LOCK");
        builder.Property(l => l.Id).HasColumnName("ID").ValueGeneratedNever();
        builder.Property(l => l.LockedBy).HasColumnName("LOCKED_BY").HasMaxLength(200);
        builder.Property(l => l.LockedAtUtc).HasColumnName("LOCKED_AT_UTC")
            .HasConversion(v => v, v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);
        builder.HasData(new OutboxLock(OutboxLock.SingletonId));
    }
}

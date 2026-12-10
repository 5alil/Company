using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BB.Infrastructure.Idempotency;

/// <summary>Maps <see cref="IdempotencyRecord"/> to IDEMPOTENCY_KEYS in the DbContext's default schema.</summary>
public sealed class IdempotencyRecordConfiguration : IEntityTypeConfiguration<IdempotencyRecord>
{
    public const string TableName = "IDEMPOTENCY_KEYS";

    public void Configure(EntityTypeBuilder<IdempotencyRecord> builder)
    {
        builder.ToTable(TableName);
        builder.HasKey(r => r.KeyHash).HasName("PK_IDEMPOTENCY_KEYS");
        builder.Property(r => r.KeyHash).HasColumnName("KEY_HASH").HasMaxLength(64).ValueGeneratedNever();
        builder.Property(r => r.Fingerprint).HasColumnName("FINGERPRINT").HasMaxLength(64).IsRequired();
        builder.Property(r => r.CreatedAtUtc).HasColumnName("CREATED_AT_UTC").HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
        builder.Property(r => r.ExpiresAtUtc).HasColumnName("EXPIRES_AT_UTC").HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
        builder.Property(r => r.ResponseStatus).HasColumnName("RESPONSE_STATUS");
        builder.Property(r => r.ContentType).HasColumnName("CONTENT_TYPE").HasMaxLength(200);
        builder.Property(r => r.Location).HasColumnName("LOCATION").HasMaxLength(2000);
        // BLOB on every provider: Oracle would otherwise make it RAW(2000).
        builder.Property(r => r.Body).HasColumnName("BODY").HasColumnType("BLOB");
        builder.HasIndex(r => r.ExpiresAtUtc).HasDatabaseName("IX_IDEMPOTENCY_KEYS_EXPIRES");
    }
}

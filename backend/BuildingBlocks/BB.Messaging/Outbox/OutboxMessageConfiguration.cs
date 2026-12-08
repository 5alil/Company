using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BB.Messaging.Outbox;

/// <summary>
/// Maps <see cref="OutboxMessage"/> to OUTBOX_MESSAGES in the DbContext's default schema.
/// A service that publishes events adds it in OnModelCreating: <c>modelBuilder.ApplyConfiguration(new OutboxMessageConfiguration())</c>.
/// </summary>
public sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public const int LastErrorMaxLength = 2000;

    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable("OUTBOX_MESSAGES");

        builder.HasKey(m => m.Id).HasName("PK_OUTBOX_MESSAGES");
        builder.Property(m => m.Id).HasColumnName("ID").ValueGeneratedOnAdd();

        builder.Property(m => m.MessageId).HasColumnName("MESSAGE_ID").IsRequired();
        builder.HasIndex(m => m.MessageId).IsUnique().HasDatabaseName("UX_OUTBOX_MESSAGES_MESSAGE_ID");

        builder.Property(m => m.Topic).HasColumnName("TOPIC").HasMaxLength(200).IsRequired();
        builder.Property(m => m.MessageKey).HasColumnName("MESSAGE_KEY").HasMaxLength(200).IsRequired();
        builder.Property(m => m.EventType).HasColumnName("EVENT_TYPE").HasMaxLength(200).IsRequired();
        // NCLOB: no size limit on the event JSON (an unbounded string would map to NVARCHAR2(2000)).
        builder.Property(m => m.Payload).HasColumnName("PAYLOAD").HasColumnType("NCLOB").IsRequired();

        builder.Property(m => m.OccurredAtUtc).HasColumnName("OCCURRED_AT_UTC")
            .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
        builder.Property(m => m.ProcessedAtUtc).HasColumnName("PROCESSED_AT_UTC")
            .HasConversion(v => v, v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);
        // The publisher reads "not processed yet, oldest first".
        builder.HasIndex(m => new { m.ProcessedAtUtc, m.Id }).HasDatabaseName("IX_OUTBOX_MESSAGES_PENDING");

        builder.Property(m => m.Attempts).HasColumnName("ATTEMPTS");
        builder.Property(m => m.LastError).HasColumnName("LAST_ERROR").HasMaxLength(LastErrorMaxLength);
        // VARCHAR2(55): a W3C traceparent is 55 ASCII characters; no NVARCHAR2 needed.
        builder.Property(m => m.TraceParent).HasColumnName("TRACE_PARENT")
            .HasMaxLength(MessageHeaders.TraceParentLength).IsUnicode(false);
    }
}

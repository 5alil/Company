using Integration.Domain.InboundMessages;
using Integration.Domain.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Integration.Infrastructure.Persistence.Configurations;

/// <summary>INT_INBOUND_MESSAGES (docs/INTEGRATION-PLAN.md D14, §9, §10). Used from phase I5.</summary>
internal sealed class InboundMessageConfiguration : IEntityTypeConfiguration<InboundMessage>
{
    public void Configure(EntityTypeBuilder<InboundMessage> builder)
    {
        builder.ToTable("INT_INBOUND_MESSAGES");
        builder.HasKey(m => m.Id).HasName("PK_INT_INBOUND_MESSAGES");
        builder.Property(m => m.Id).HasColumnName("RECEIPT_ID").ValueGeneratedNever();
        builder.Property(m => m.PartnerId).HasColumnName("PARTNER_ID").HasMaxLength(Ids.MaxLength).IsRequired();
        builder.Property(m => m.EventType).HasColumnName("EVENT_TYPE").HasMaxLength(Ids.MaxLength).IsRequired();
        builder.Property(m => m.EventId).HasColumnName("EVENT_ID").HasMaxLength(200).IsRequired();
        builder.Property(m => m.Body).HasColumnName("BODY").HasColumnType("CLOB").IsRequired();
        builder.Property(m => m.State).HasColumnName("STATE").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(m => m.Attempts).HasColumnName("ATTEMPTS");
        builder.Property(m => m.LastErrorId).HasColumnName("LAST_ERROR_ID").HasMaxLength(50);
        builder.Property(m => m.TraceId).HasColumnName("TRACE_ID").HasMaxLength(32);
        builder.Property(m => m.ReceivedAtUtc).HasColumnName("RECEIVED_AT_UTC").AsUtc();
        builder.Property(m => m.ProcessedAtUtc).HasColumnName("PROCESSED_AT_UTC").AsUtc();

        // A partner that resends an event gets the original receipt (§9 step 3).
        builder.HasIndex(m => new { m.PartnerId, m.EventId }).IsUnique().HasDatabaseName("UX_INT_INBOUND_PARTNER_EVENT");
        builder.HasIndex(m => new { m.State, m.ReceivedAtUtc }).HasDatabaseName("IX_INT_INBOUND_STATE_AT");
    }
}

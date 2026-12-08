using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BB.Messaging.Inbox;

/// <summary>
/// A message this service already handled (one row of INBOX_MESSAGES). Kafka delivers at least once, so the same
/// message can arrive again; its id found here means "already done, skip".
/// </summary>
public sealed class InboxMessage
{
    public InboxMessage(Guid messageId, string topic, string eventType, DateTime handledAtUtc)
    {
        MessageId = messageId;
        Topic = topic;
        EventType = eventType;
        HandledAtUtc = handledAtUtc;
    }

    public Guid MessageId { get; private set; }

    public string Topic { get; private set; }

    public string EventType { get; private set; }

    public DateTime HandledAtUtc { get; private set; }
}

/// <summary>
/// Maps <see cref="InboxMessage"/> to INBOX_MESSAGES in the DbContext's default schema.
/// A service that consumes events adds it in OnModelCreating: <c>modelBuilder.ApplyConfiguration(new InboxMessageConfiguration())</c>.
/// </summary>
public sealed class InboxMessageConfiguration : IEntityTypeConfiguration<InboxMessage>
{
    public void Configure(EntityTypeBuilder<InboxMessage> builder)
    {
        builder.ToTable("INBOX_MESSAGES");

        // The primary key is the guarantee: two copies handled at the same time cannot both commit.
        builder.HasKey(m => m.MessageId).HasName("PK_INBOX_MESSAGES");
        builder.Property(m => m.MessageId).HasColumnName("MESSAGE_ID").ValueGeneratedNever();
        builder.Property(m => m.Topic).HasColumnName("TOPIC").HasMaxLength(200).IsRequired();
        builder.Property(m => m.EventType).HasColumnName("EVENT_TYPE").HasMaxLength(200).IsRequired();
        builder.Property(m => m.HandledAtUtc).HasColumnName("HANDLED_AT_UTC")
            .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
    }
}

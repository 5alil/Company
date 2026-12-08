using Audit.Domain.AuditRecords;
using Audit.Domain.AuditUsers;
using BB.Messaging.Inbox;
using Microsoft.EntityFrameworkCore;

namespace Audit.Infrastructure.Persistence;

/// <summary>
/// EF Core DbContext of the Audit service. Every table lives in the AUDITLOG schema (AUDIT is an Oracle reserved word,
/// so no user can have that name): the audit records (AUDIT_RECORDS), the copy of Identity's users (USERS) and the Kafka
/// inbox (INBOX_MESSAGES). The service publishes nothing, so it has no outbox.
/// </summary>
public sealed class AuditDbContext(DbContextOptions<AuditDbContext> options) : DbContext(options)
{
    public const string Schema = "AUDITLOG";

    public DbSet<AuditRecord> Records => Set<AuditRecord>();

    public DbSet<AuditUser> Users => Set<AuditUser>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AuditDbContext).Assembly);

        // INBOX_MESSAGES: Identity's security and user events already stored (de-duplication).
        modelBuilder.ApplyConfiguration(new InboxMessageConfiguration());
    }
}

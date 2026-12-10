using AuthZ.Domain.Roles;
using BB.Infrastructure.Idempotency;
using BB.Infrastructure.Jobs;
using BB.Messaging.Inbox;
using BB.Messaging.Outbox;
using Catalog = AuthZ.Domain.PermissionCatalog.PermissionCatalog;
using Microsoft.EntityFrameworkCore;
using UserAccessAggregate = AuthZ.Domain.UserAccess.UserAccess;

namespace AuthZ.Infrastructure.Persistence;

/// <summary>
/// EF Core DbContext of the Authorization service. Every table lives in the AUTHZ schema: the permission catalog
/// (PERMISSION_SERVICES, PERMISSIONS), roles (ROLES, ROLE_PERMISSIONS), users and their roles (USERS, USER_ROLES), and
/// the Kafka inbox and outbox.
/// </summary>
public sealed class AuthZDbContext(DbContextOptions<AuthZDbContext> options) : DbContext(options)
{
    public const string Schema = "AUTHZ";

    public DbSet<Catalog> Catalogs => Set<Catalog>();

    public DbSet<Role> Roles => Set<Role>();

    public DbSet<UserAccessAggregate> Users => Set<UserAccessAggregate>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AuthZDbContext).Assembly);

        // OUTBOX_MESSAGES: snapshots waiting to be sent to Kafka; INBOX_MESSAGES: manifests and user events already handled.
        modelBuilder.ApplyConfiguration(new OutboxMessageConfiguration());
        modelBuilder.ApplyConfiguration(new OutboxLockConfiguration());
        // Idempotency-Key requests (round-3 B-03, BB.Web WithIdempotency).
        modelBuilder.ApplyConfiguration(new IdempotencyRecordConfiguration());
        modelBuilder.ApplyConfiguration(new InboxMessageConfiguration());

        // JOB_LOCK (round-3 A-02): one row per job that must run on one pod at a time.
        modelBuilder.ApplyConfiguration(new JobLockConfiguration(AuthZJobs.SnapshotReconciler));
    }
}

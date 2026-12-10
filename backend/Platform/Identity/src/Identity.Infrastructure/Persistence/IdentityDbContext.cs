using BB.Infrastructure.Idempotency;
using BB.Messaging.Outbox;
using Identity.Domain.Users;
using Identity.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence;

/// <summary>
/// EF Core DbContext of the Identity service. Every table lives in the IDENTITY schema: users and their credentials,
/// the OpenID Connect server's tables (OIDC_*), and the Kafka outbox.
/// </summary>
public sealed class IdentityDbContext(DbContextOptions<IdentityDbContext> options) : DbContext(options)
{
    public const string Schema = "IDENTITY";

    public DbSet<User> Users => Set<User>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(IdentityDbContext).Assembly);

        // OUTBOX_MESSAGES: integration and security events waiting to be sent to Kafka (BB.Messaging).
        modelBuilder.ApplyConfiguration(new OutboxMessageConfiguration());
        modelBuilder.ApplyConfiguration(new OutboxLockConfiguration());
        // Idempotency-Key requests (round-3 B-03, BB.Web WithIdempotency).
        modelBuilder.ApplyConfiguration(new IdempotencyRecordConfiguration());

        // OpenIddict: applications (clients), authorizations (sessions), scopes, tokens.
        modelBuilder.UseOpenIddict();
        OpenIddictOracleMapping.Apply(modelBuilder);
    }
}

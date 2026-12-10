using Audit.Application.Abstractions;
using Audit.Application.Features.AuditRecords.Queries;
using Audit.Application.Features.AuditUsers.Queries;
using Audit.Application.Features.Retention;
using Audit.Domain.AuditRecords;
using Audit.Domain.AuditUsers;
using Audit.Infrastructure.BackgroundJobs;
using Audit.Infrastructure.Caching;
using Audit.Infrastructure.Messaging.Consumers;
using Audit.Infrastructure.Persistence;
using Audit.Infrastructure.Persistence.ReadModels;
using Audit.Infrastructure.Persistence.Repositories;
using Audit.Infrastructure.Time;
using BB.Caching;
using BB.Infrastructure.Jobs;
using BB.Infrastructure.Persistence;
using BB.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Audit.Infrastructure;

/// <summary>
/// Registers the Audit infrastructure: Oracle persistence (AUDITLOG schema), repositories and read stores (facets cached), clock, and the
/// consumers (inbox) of the services' data changes, Identity's security events and Identity's user events, and the
/// retention job (<c>Audit:Retention</c>).
/// </summary>
public static class DependencyInjection
{
    public const string ConnectionStringName = "AuditDb";

    public static IServiceCollection AddAuditInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetPlatformConnectionString(ConnectionStringName);
        var database = configuration.GetDatabaseOptions();

        // Readiness fails while this pod cannot reach Oracle (round-2 A-06).
        services.AddPlatformDatabaseReadiness<AuditDbContext>(configuration);
        services.AddDbContext<AuditDbContext>(options => options
            .UseOracle(connectionString, oracle =>
            {
                oracle.MigrationsHistoryTable("__EFMigrationsHistory", AuditDbContext.Schema);
                oracle.CommandTimeout(database.CommandTimeoutSeconds());
                oracle.UseOracleSQLCompatibility(OracleSQLCompatibility.DatabaseVersion23);
            }));

        services.AddScoped<IAuditRecordRepository, AuditRecordRepository>();
        services.AddScoped<IAuditUserRepository, AuditUserRepository>();
        // The filter values (facets) go through the cache (5 min, shared by every pod in Redis); Oracle is the keyed "source".
        services.AddKeyedScoped<IAuditRecordReadStore, AuditRecordReadStore>(CachedAuditRecordReadStore.SourceKey);
        services.AddScoped<IAuditRecordReadStore, CachedAuditRecordReadStore>();
        services.AddPlatformCaching(configuration, serviceName: "audit");
        services.AddScoped<IAuditUserReadStore, AuditUserReadStore>();
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IClock, SystemClock>();

        // Every service's data changes and Identity's security events → AUDIT_RECORDS; Identity's users → USERS copy.
        services.AddKafkaMessaging(configuration);
        services.AddKafkaConsumer<AuditEntriesConsumer>();
        services.AddKafkaConsumer<IdentitySecurityEventsConsumer>();
        services.AddKafkaConsumer<IdentityUserEventsConsumer>();

        // Retention (§11): deletes records older than Audit:Retention:Days, in batches. Wrong settings stop the start.
        services.AddOptions<AuditRetentionOptions>()
            .Bind(configuration.GetSection(AuditRetentionOptions.SectionName))
            .Validate(o => o.IsValid(), "Invalid Audit:Retention settings: Days >= 1, Interval >= 00:01:00, BatchSize 1..100000.")
            .ValidateOnStart();
        services.AddScoped<IExpiredRecordsPurger, ExpiredRecordsPurger>();
        // Every pod runs the job's timer; JOB_LOCK lets one pod run each cycle (round-3 A-02).
        services.AddJobLock<AuditDbContext>();
        services.AddHostedService<AuditRetentionJob>();
        return services;
    }
}

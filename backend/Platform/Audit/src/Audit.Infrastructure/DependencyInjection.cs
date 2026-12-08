using Audit.Application.Abstractions;
using Audit.Application.Features.AuditRecords.Queries;
using Audit.Application.Features.AuditUsers.Queries;
using Audit.Domain.AuditRecords;
using Audit.Domain.AuditUsers;
using Audit.Infrastructure.Messaging.Consumers;
using Audit.Infrastructure.Persistence;
using Audit.Infrastructure.Persistence.ReadModels;
using Audit.Infrastructure.Persistence.Repositories;
using Audit.Infrastructure.Time;
using BB.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Audit.Infrastructure;

/// <summary>
/// Registers the Audit infrastructure: Oracle persistence (AUDITLOG schema), repositories and read stores, clock, and the
/// consumers (inbox) of the services' data changes, Identity's security events and Identity's user events.
/// </summary>
public static class DependencyInjection
{
    public const string ConnectionStringName = "AuditDb";

    public static IServiceCollection AddAuditInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName)
            ?? throw new InvalidOperationException($"Connection string '{ConnectionStringName}' is not configured.");

        services.AddDbContext<AuditDbContext>(options => options
            .UseOracle(connectionString, oracle =>
            {
                oracle.MigrationsHistoryTable("__EFMigrationsHistory", AuditDbContext.Schema);
                oracle.UseOracleSQLCompatibility(OracleSQLCompatibility.DatabaseVersion23);
            }));

        services.AddScoped<IAuditRecordRepository, AuditRecordRepository>();
        services.AddScoped<IAuditUserRepository, AuditUserRepository>();
        services.AddScoped<IAuditRecordReadStore, AuditRecordReadStore>();
        services.AddScoped<IAuditUserReadStore, AuditUserReadStore>();
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IClock, SystemClock>();

        // Every service's data changes and Identity's security events → AUDIT_RECORDS; Identity's users → USERS copy.
        services.AddKafkaMessaging(configuration);
        services.AddKafkaConsumer<AuditEntriesConsumer>();
        services.AddKafkaConsumer<IdentitySecurityEventsConsumer>();
        services.AddKafkaConsumer<IdentityUserEventsConsumer>();
        return services;
    }
}

using Audit.Application.Features.AuditRecords.Queries.GetAuditRecord;
using Audit.Application.Features.AuditRecords.Queries.GetEntityHistory;
using Audit.Application.Features.AuditRecords.Queries.GetFacets;
using Audit.Application.Features.AuditRecords.Queries.SearchAuditTrail;
using Audit.Application.Features.AuditUsers.Queries.ListAuditUsers;
using Audit.Application.Features.Retention.Commands.PurgeExpiredRecords;
using Audit.Application.IntegrationEventHandlers;
using Audit.Application.IntegrationEventHandlers.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace Audit.Application;

/// <summary>
/// Registers the Audit query handlers, the retention command and the handlers of the services' audit entries and
/// Identity's events.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddAuditApplication(this IServiceCollection services)
    {
        services.AddScoped<SearchAuditTrailQueryHandler>();
        services.AddScoped<GetAuditRecordQueryHandler>();
        services.AddScoped<GetEntityHistoryQueryHandler>();
        services.AddScoped<GetFacetsQueryHandler>();
        services.AddScoped<ListAuditUsersQueryHandler>();
        services.AddScoped<PurgeExpiredRecordsCommandHandler>();

        services.AddScoped<AuditEntryReceivedHandler>();
        services.AddScoped<SecurityEventsHandler>();
        services.AddScoped<UserEventsHandler>();
        return services;
    }
}

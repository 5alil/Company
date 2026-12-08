using Audit.Domain.AuditRecords;
using Audit.Domain.AuditRecords.Enums;

namespace Audit.Application.Features.AuditRecords.Queries;

/// <summary>Read side of audit records (no tracking). Every method takes the categories the caller may see.</summary>
public interface IAuditRecordReadStore
{
    /// <summary>
    /// Newest first (<c>OccurredAtUtc</c> desc, then <see cref="AuditRecordRow.Position"/> desc), strictly after
    /// <see cref="AuditSearchCriteria.After"/>, at most <see cref="AuditSearchCriteria.Take"/>.
    /// </summary>
    Task<IReadOnlyList<AuditRecordRow>> SearchAsync(AuditSearchCriteria criteria, CancellationToken cancellationToken);

    Task<AuditRecord?> GetByIdAsync(AuditRecordId id, IReadOnlyCollection<AuditCategory> categories, CancellationToken cancellationToken);

    /// <summary>Every record of one entity, oldest first, at most <paramref name="take"/>.</summary>
    Task<IReadOnlyList<AuditRecord>> GetEntityHistoryAsync(
        string service, string entityType, string entityId, IReadOnlyCollection<AuditCategory> categories, int take, CancellationToken cancellationToken);

    /// <summary>The distinct (category, service, entity type, action) combinations present.</summary>
    Task<IReadOnlyList<AuditFacetRow>> GetFacetRowsAsync(IReadOnlyCollection<AuditCategory> categories, CancellationToken cancellationToken);
}

/// <summary>Filters of a search. Null = no filter on that field. <see cref="Text"/> is matched in entity label, entity id and actor name.</summary>
public sealed record AuditSearchCriteria(
    IReadOnlyCollection<AuditCategory> Categories,
    string? Service,
    string? EntityType,
    string? EntityId,
    string? Action,
    Guid? ActorId,
    string? CorrelationId,
    DateTime? FromUtc,
    DateTime? ToUtc,
    string? Text,
    AuditCursor? After,
    int Take);

/// <summary>A record with its storage position: a number that grows with every stored record, the tie-breaker of the paging order.</summary>
public sealed record AuditRecordRow(AuditRecord Record, long Position);

public sealed record AuditFacetRow(AuditCategory Category, string Service, string EntityType, string Action);

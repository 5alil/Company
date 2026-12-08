namespace Audit.Application.Features.AuditRecords.Queries.SearchAuditTrail;

/// <summary>
/// Search the audit trail, newest first, one page at a time. Null filters are not applied. With no
/// <see cref="From"/>, <see cref="To"/> or <see cref="CorrelationId"/>, the last <see cref="SearchAuditTrailQueryHandler.DefaultDays"/>
/// days are searched.
/// </summary>
public sealed record SearchAuditTrailQuery(
    AuditAccess Access,
    string? Category = null,
    string? Service = null,
    string? EntityType = null,
    string? EntityId = null,
    string? Action = null,
    Guid? ActorId = null,
    string? CorrelationId = null,
    DateTime? From = null,
    DateTime? To = null,
    string? Text = null,
    string? Cursor = null,
    int PageSize = SearchAuditTrailQueryHandler.DefaultPageSize);

/// <summary>One page. <see cref="NextCursor"/> is null on the last page.</summary>
public sealed record AuditPage(IReadOnlyList<AuditRecordDto> Items, string? NextCursor);

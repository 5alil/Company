namespace Audit.Application.Features.AuditRecords.Queries.GetEntityHistory;

/// <summary>Get the history of one record (<paramref name="Service"/> / <paramref name="EntityType"/> / <paramref name="EntityId"/>), oldest first.</summary>
public sealed record GetEntityHistoryQuery(AuditAccess Access, string Service, string EntityType, string EntityId);

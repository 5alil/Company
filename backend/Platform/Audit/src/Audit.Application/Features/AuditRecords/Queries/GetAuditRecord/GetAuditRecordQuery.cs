namespace Audit.Application.Features.AuditRecords.Queries.GetAuditRecord;

/// <summary>Get one audit record with all its changes or details.</summary>
public sealed record GetAuditRecordQuery(AuditAccess Access, Guid Id);

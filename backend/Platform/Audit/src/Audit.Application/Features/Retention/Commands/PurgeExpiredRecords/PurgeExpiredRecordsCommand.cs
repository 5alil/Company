using Audit.Domain.RetentionPolicies;

namespace Audit.Application.Features.Retention.Commands.PurgeExpiredRecords;

/// <summary>Deletes the audit records older than <paramref name="Policy"/> allows, <paramref name="BatchSize"/> at a time.</summary>
public sealed record PurgeExpiredRecordsCommand(RetentionPolicy Policy, int BatchSize);

/// <summary>What one run deleted: records that happened before <paramref name="CutoffUtc"/>.</summary>
public sealed record PurgeExpiredRecordsResult(DateTime CutoffUtc, int Deleted, int Batches);

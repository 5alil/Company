using Audit.Application.Features.Retention;
using Microsoft.EntityFrameworkCore;

namespace Audit.Infrastructure.Persistence;

/// <summary>
/// One batch of the retention job: a single <c>DELETE</c> of at most <c>batchSize</c> expired records, found through the
/// time index (IX_AUDIT_RECORDS_OCCURRED). The statement commits on its own, so its locks last only that long.
/// </summary>
internal sealed class ExpiredRecordsPurger(AuditDbContext db) : IExpiredRecordsPurger
{
    public Task<int> DeleteBatchAsync(DateTime cutoffUtc, int batchSize, CancellationToken cancellationToken) =>
        db.Records
            .Where(r => r.OccurredAtUtc < cutoffUtc)
            .OrderBy(r => r.OccurredAtUtc)
            .Take(batchSize)
            .ExecuteDeleteAsync(cancellationToken);
}

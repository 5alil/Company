namespace Audit.Application.Features.Retention;

/// <summary>Deletes expired audit records. Used only by the retention job; the API never deletes (decision A6).</summary>
public interface IExpiredRecordsPurger
{
    /// <summary>
    /// Deletes at most <paramref name="batchSize"/> records that happened strictly before <paramref name="cutoffUtc"/>,
    /// in one short statement of its own (no long lock), and returns how many were deleted.
    /// </summary>
    Task<int> DeleteBatchAsync(DateTime cutoffUtc, int batchSize, CancellationToken cancellationToken);
}

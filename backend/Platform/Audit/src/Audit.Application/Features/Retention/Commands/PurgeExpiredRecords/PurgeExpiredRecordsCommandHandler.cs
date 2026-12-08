using Audit.Application.Abstractions;

namespace Audit.Application.Features.Retention.Commands.PurgeExpiredRecords;

/// <summary>
/// Handles <see cref="PurgeExpiredRecordsCommand"/>: the cutoff is fixed once at the start of the run, then batches are
/// deleted until one comes back smaller than the batch size. Each batch is its own statement and transaction, so the
/// table is never locked for long and new records keep arriving while old ones are deleted.
/// </summary>
public sealed class PurgeExpiredRecordsCommandHandler(IExpiredRecordsPurger purger, IClock clock)
{
    public async Task<PurgeExpiredRecordsResult> Handle(PurgeExpiredRecordsCommand command, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(command.BatchSize, 1);

        var cutoff = command.Policy.CutoffFor(clock.UtcNow);
        var deleted = 0;
        var batches = 0;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var count = await purger.DeleteBatchAsync(cutoff, command.BatchSize, cancellationToken);
            if (count > 0)
            {
                deleted += count;
                batches++;
            }

            if (count < command.BatchSize)
            {
                return new PurgeExpiredRecordsResult(cutoff, deleted, batches);
            }
        }
    }
}

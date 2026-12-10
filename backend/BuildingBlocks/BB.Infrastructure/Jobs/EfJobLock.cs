using System.Data.Common;
using BB.Application.Jobs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace BB.Infrastructure.Jobs;

/// <summary>
/// <see cref="IJobLock"/> on the service's own database, the same pattern as the outbox lock (round-2 A-01): a run opens
/// a transaction on its own connection and takes its JOB_LOCK row with <c>SELECT … FOR UPDATE NOWAIT</c>. A pod that finds
/// the row taken (ORA-00054) skips the run. The work runs in its own scope (its own DbContext), and the lock transaction
/// commits the new LAST_RUN_UTC only when the work succeeds, so a failed run is retried by the next tick of any pod.
/// </summary>
public sealed class EfJobLock<TDbContext>(IServiceScopeFactory scopeFactory, TimeProvider timeProvider) : IJobLock
    where TDbContext : DbContext
{
    /// <summary>ORA-00054: resource busy and acquire with NOWAIT specified.</summary>
    private const string OracleResourceBusy = "ORA-00054";

    public async Task<JobLockOutcome> RunAsync(string jobName, TimeSpan minimumGap, Func<CancellationToken, Task> work, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TDbContext>();
        var now = timeProvider.GetUtcNow().UtcDateTime;

        if (!IsOracle(db))
        {
            // Other providers (SQLite in tests) have no row locks and one writer: check the gap, run, then record it.
            await db.Database.OpenConnectionAsync(cancellationToken);
            try
            {
                var (_, last) = await TryLockAsync(db, null, jobName, cancellationToken);
                if (last is { } previous && now - previous < minimumGap)
                {
                    return JobLockOutcome.RanRecently;
                }

                await work(cancellationToken);
                await MarkStartedAsync(db, null, jobName, now, cancellationToken);
                return JobLockOutcome.Ran;
            }
            finally
            {
                await db.Database.CloseConnectionAsync();
            }
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var row = await TryLockAsync(db, transaction.GetDbTransaction(), jobName, cancellationToken);
        if (!row.Locked)
        {
            return JobLockOutcome.HeldElsewhere;
        }

        if (row.LastRunUtc is { } lastRun && now - lastRun < minimumGap)
        {
            return JobLockOutcome.RanRecently;
        }

        // Recorded in the lock's transaction: committed only when the work succeeds (a failure rolls it back).
        await MarkStartedAsync(db, transaction.GetDbTransaction(), jobName, now, cancellationToken);
        await work(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return JobLockOutcome.Ran;
    }

    /// <returns>Locked false when another transaction holds the row; otherwise the row's LAST_RUN_UTC.</returns>
    private static async Task<(bool Locked, DateTime? LastRunUtc)> TryLockAsync(TDbContext db, DbTransaction? transaction, string jobName, CancellationToken cancellationToken)
    {
        var (table, oracle) = Table(db);
        await using var select = db.Database.GetDbConnection().CreateCommand();
        select.Transaction = transaction;
        select.CommandText = $"SELECT LAST_RUN_UTC FROM {table} WHERE NAME = {Parameter(select, oracle, "jobName", jobName)}"
            + (oracle ? " FOR UPDATE NOWAIT" : string.Empty);
        try
        {
            await using var reader = await select.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                throw new InvalidOperationException(
                    $"{table} has no row '{jobName}': the migration that adds the job has not run.");
            }

            return (true, reader.IsDBNull(0) ? null : DateTime.SpecifyKind(reader.GetDateTime(0), DateTimeKind.Utc));
        }
        catch (DbException ex) when (ex.Message.Contains(OracleResourceBusy, StringComparison.Ordinal))
        {
            return (false, null);
        }
    }

    private static async Task MarkStartedAsync(TDbContext db, DbTransaction? transaction, string jobName, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var (table, oracle) = Table(db);
        await using var update = db.Database.GetDbConnection().CreateCommand();
        update.Transaction = transaction;
        var holder = Environment.MachineName.Length > 200 ? Environment.MachineName[..200] : Environment.MachineName;
        // Not ":by"/":at": BY and AT are reserved in Oracle (ORA-01745).
        update.CommandText = $"UPDATE {table} SET LOCKED_BY = {Parameter(update, oracle, "lockedBy", holder)}, "
            + $"LAST_RUN_UTC = {Parameter(update, oracle, "lastRun", nowUtc)} WHERE NAME = {Parameter(update, oracle, "jobName", jobName)}";
        await update.ExecuteNonQueryAsync(cancellationToken);
    }

    private static bool IsOracle(TDbContext db) => db.Database.ProviderName?.Contains("Oracle", StringComparison.OrdinalIgnoreCase) == true;

    private static string Parameter(DbCommand command, bool oracle, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
        return (oracle ? ":" : "@") + name;
    }

    private static (string Table, bool Oracle) Table(TDbContext db)
    {
        var entity = db.Model.FindEntityType(typeof(JobLock))
            ?? throw new InvalidOperationException(
                $"{typeof(TDbContext).Name} has no job lock: apply {nameof(JobLockConfiguration)} with the job's name.");
        var sql = db.GetService<ISqlGenerationHelper>();
        return (sql.DelimitIdentifier(entity.GetTableName()!, entity.GetSchema()), IsOracle(db));
    }
}

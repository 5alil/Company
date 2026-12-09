using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace BB.Messaging.Outbox;

/// <summary>
/// Takes the OUTBOX_LOCK row inside the round's transaction. On Oracle it is <c>SELECT … FOR UPDATE NOWAIT</c>: when
/// another pod holds the row the call returns false at once (ORA-00054) and this pod skips the round. The lock ends with
/// the transaction (commit, rollback, or the session dying with its pod), so a crashed pod never keeps it.
/// </summary>
internal static class OutboxPublishLock
{
    /// <summary>ORA-00054: resource busy and acquire with NOWAIT specified.</summary>
    private const string OracleResourceBusy = "ORA-00054";

    /// <returns>True when this transaction now holds the lock; false when another one does.</returns>
    public static async Task<bool> TryAcquireAsync(DbContext db, IDbContextTransaction transaction, string holder, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var table = QualifiedTableName(db);
        var oracle = db.Database.ProviderName?.Contains("Oracle", StringComparison.OrdinalIgnoreCase) == true;
        var connection = db.Database.GetDbConnection();

        await using (var select = connection.CreateCommand())
        {
            select.Transaction = transaction.GetDbTransaction();
            // Other providers (SQLite in tests) have no row locks: their single writer serializes the rounds.
            select.CommandText = oracle
                ? $"SELECT ID FROM {table} WHERE ID = {OutboxLock.SingletonId} FOR UPDATE NOWAIT"
                : $"SELECT ID FROM {table} WHERE ID = {OutboxLock.SingletonId}";
            try
            {
                if (await select.ExecuteScalarAsync(cancellationToken) is null)
                {
                    throw new InvalidOperationException(
                        $"{table} has no row {OutboxLock.SingletonId}: the migration that adds the outbox lock has not run.");
                }
            }
            catch (DbException ex) when (ex.Message.Contains(OracleResourceBusy, StringComparison.Ordinal))
            {
                return false;
            }
        }

        await using var update = connection.CreateCommand();
        update.Transaction = transaction.GetDbTransaction();
        // Not ":by"/":at": BY and AT are reserved in Oracle (ORA-01745).
        var prefix = oracle ? ":" : "@";
        var lockedBy = update.CreateParameter();
        lockedBy.ParameterName = "lockedBy";
        lockedBy.Value = holder.Length > 200 ? holder[..200] : holder;
        var lockedAt = update.CreateParameter();
        lockedAt.ParameterName = "lockedAt";
        lockedAt.Value = nowUtc;
        update.Parameters.Add(lockedBy);
        update.Parameters.Add(lockedAt);
        update.CommandText = $"UPDATE {table} SET LOCKED_BY = {prefix}lockedBy, LOCKED_AT_UTC = {prefix}lockedAt WHERE ID = {OutboxLock.SingletonId}";
        await update.ExecuteNonQueryAsync(cancellationToken);
        return true;
    }

    private static string QualifiedTableName(DbContext db)
    {
        var entity = db.Model.FindEntityType(typeof(OutboxLock))
            ?? throw new InvalidOperationException(
                $"{db.GetType().Name} has no outbox lock: apply {nameof(OutboxLockConfiguration)} next to {nameof(OutboxMessageConfiguration)}.");
        var sql = db.GetService<ISqlGenerationHelper>();
        return sql.DelimitIdentifier(entity.GetTableName()!, entity.GetSchema());
    }
}

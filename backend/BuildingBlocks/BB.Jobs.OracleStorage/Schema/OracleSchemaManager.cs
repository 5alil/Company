using System.Text;
using Dapper;
using Oracle.ManagedDataAccess.Client;

namespace Hangfire.Oracle.Core.Schema;

/// <summary>
/// Installs and migrates the Oracle database objects used by Hangfire.
/// </summary>
/// <remarks>
/// Fork changes (see README.md): schema version 3 (wider server id and lock resource, unique job parameter,
/// queue index by job), migrations from 1.0.3 (version 1) and 1.0.4 (version 2), the caller's
/// <c>CURRENT_SCHEMA</c> is restored afterwards, and the version can be read for a named schema.
/// </remarks>
public static class OracleSchemaManager
{
    private const string SchemaVersionKey = "schema:version";

    /// <summary>The schema version this code installs and expects.</summary>
    public const int CurrentSchemaVersion = 3;

    private static readonly string[] _requiredTables =
    {
        "JOB", "JOB_STATE", "JOB_PARAMETER", "JOB_QUEUE", "SERVER", "SET",
        "COUNTER", "HASH", "LIST", "AGGREGATED_COUNTER", "DISTRIBUTED_LOCK"
    };

    private static readonly string[] _requiredSequences =
    {
        "JOB_SEQ", "JOB_STATE_SEQ", "JOB_PARAMETER_SEQ", "JOB_QUEUE_SEQ", "SET_SEQ",
        "COUNTER_SEQ", "HASH_SEQ", "LIST_SEQ", "AGG_COUNTER_SEQ"
    };

    /// <summary>
    /// Creates missing objects and applies data-preserving migrations.
    /// </summary>
    public static void EnsureSchemaCreated(
        OracleConnection connection,
        string tablePrefix = "HF_",
        string? schemaName = null)
    {
        EnsureSchemaCreated(connection, tablePrefix, schemaName, 30);
    }

    /// <summary>
    /// Creates missing objects and applies data-preserving migrations using the specified command timeout.
    /// Safe to run again (idempotent). The connection's <c>CURRENT_SCHEMA</c> is restored afterwards.
    /// </summary>
    public static void EnsureSchemaCreated(
        OracleConnection connection,
        string tablePrefix,
        string? schemaName,
        int commandTimeout)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentOutOfRangeException.ThrowIfNegative(commandTimeout);

        var prefix = OracleIdentifier.ValidatePrefix(tablePrefix, nameof(tablePrefix));
        var schema = string.IsNullOrWhiteSpace(schemaName)
            ? null
            : OracleIdentifier.Validate(schemaName, nameof(schemaName));

        EnsureOpen(connection);
        var originalSchema = CurrentSchema(connection, commandTimeout);
        SetCurrentSchema(connection, schema, commandTimeout);

        try
        {
            var owner = schema ?? originalSchema;

            // Migrations that must run before the install script (it would otherwise fail on the old objects).
            MigrateBeforeInstall(connection, prefix, owner, commandTimeout);

            foreach (var statement in SplitStatements(LoadInstallScript().Replace("HF_", prefix, StringComparison.Ordinal)))
            {
                // ORA-00955: the object exists. ORA-01408: an index on the same columns exists under another name.
                ExecuteDdl(connection, statement, commandTimeout, 955, 1408);
            }

            MigrateFromVersionOne(connection, prefix, owner, commandTimeout);
            SetSchemaVersion(connection, prefix, commandTimeout);
            VerifySchema(connection, prefix, owner, commandTimeout);
        }
        finally
        {
            SetCurrentSchema(connection, originalSchema, commandTimeout);
        }
    }

    /// <summary>
    /// Returns whether every required table and sequence exists.
    /// </summary>
    public static bool TablesExist(
        OracleConnection connection,
        string tablePrefix = "HF_",
        string? schemaName = null)
    {
        ArgumentNullException.ThrowIfNull(connection);
        var prefix = OracleIdentifier.ValidatePrefix(tablePrefix, nameof(tablePrefix));
        var schema = string.IsNullOrWhiteSpace(schemaName)
            ? null
            : OracleIdentifier.Validate(schemaName, nameof(schemaName));

        EnsureOpen(connection);
        var owner = schema ?? CurrentSchema(connection, 30);
        return _requiredTables.All(name => ObjectExists(connection, "TABLE", prefix + name, owner, 30))
            && _requiredSequences.All(name => ObjectExists(connection, "SEQUENCE", prefix + name, owner, 30));
    }

    /// <summary>
    /// Gets the installed schema version in the connection's current schema, or zero when absent.
    /// </summary>
    public static int GetSchemaVersion(OracleConnection connection, string tablePrefix = "HF_")
    {
        return GetSchemaVersion(connection, tablePrefix, null);
    }

    /// <summary>
    /// Gets the installed schema version in <paramref name="schemaName"/> (or the current schema), or zero when the
    /// tables or the version row are absent.
    /// </summary>
    public static int GetSchemaVersion(OracleConnection connection, string tablePrefix, string? schemaName)
    {
        ArgumentNullException.ThrowIfNull(connection);
        var prefix = OracleIdentifier.ValidatePrefix(tablePrefix, nameof(tablePrefix));
        var qualifier = string.IsNullOrWhiteSpace(schemaName)
            ? string.Empty
            : OracleIdentifier.Validate(schemaName, nameof(schemaName)) + ".";
        EnsureOpen(connection);

        try
        {
            var value = connection.ExecuteScalar<string?>(
                $"SELECT VALUE FROM {qualifier}{prefix}HASH WHERE KEY_NAME = :pKey AND FIELD = 'Version'",
                new { pKey = SchemaVersionKey },
                commandTimeout: 30);
            return int.TryParse(value, out var version) ? version : 0;
        }
        catch (OracleException ex) when (ex.Number == 942)
        {
            return 0;
        }
    }

    /// <summary>
    /// Drops all Hangfire tables and sequences in the current schema. Deletes every job: never use it as a rollback.
    /// </summary>
    public static void DropSchema(OracleConnection connection, string tablePrefix = "HF_")
    {
        DropSchema(connection, tablePrefix, null);
    }

    /// <summary>
    /// Drops all Hangfire tables and sequences in <paramref name="schemaName"/> (or the current schema).
    /// Deletes every job: never use it as a rollback.
    /// </summary>
    public static void DropSchema(OracleConnection connection, string tablePrefix, string? schemaName)
    {
        ArgumentNullException.ThrowIfNull(connection);
        var prefix = OracleIdentifier.ValidatePrefix(tablePrefix, nameof(tablePrefix));
        var qualifier = string.IsNullOrWhiteSpace(schemaName)
            ? string.Empty
            : OracleIdentifier.Validate(schemaName, nameof(schemaName)) + ".";
        EnsureOpen(connection);

        foreach (var table in _requiredTables.AsEnumerable().Reverse())
        {
            ExecuteDdl(connection, $"DROP TABLE {qualifier}{prefix}{table} CASCADE CONSTRAINTS PURGE", 30, 942);
        }

        foreach (var sequence in _requiredSequences)
        {
            ExecuteDdl(connection, $"DROP SEQUENCE {qualifier}{prefix}{sequence}", 30, 2289);
        }
    }

    internal static IReadOnlyList<string> SplitStatements(string script)
    {
        ArgumentNullException.ThrowIfNull(script);

        var statements = new List<string>();
        var current = new StringBuilder();
        var inString = false;
        var inLineComment = false;
        var inBlockComment = false;

        for (var index = 0; index < script.Length; index++)
        {
            var character = script[index];
            var next = index + 1 < script.Length ? script[index + 1] : '\0';

            if (inLineComment)
            {
                if (character is '\r' or '\n')
                {
                    inLineComment = false;
                    current.Append(' ');
                }

                continue;
            }

            if (inBlockComment)
            {
                if (character == '*' && next == '/')
                {
                    inBlockComment = false;
                    index++;
                    current.Append(' ');
                }

                continue;
            }

            if (!inString && character == '-' && next == '-')
            {
                inLineComment = true;
                index++;
                continue;
            }

            if (!inString && character == '/' && next == '*')
            {
                inBlockComment = true;
                index++;
                continue;
            }

            if (character == '\'')
            {
                current.Append(character);
                if (inString && next == '\'')
                {
                    current.Append(next);
                    index++;
                    continue;
                }

                inString = !inString;
                continue;
            }

            if (!inString && character == ';')
            {
                AddStatement(statements, current);
                continue;
            }

            current.Append(character);
        }

        if (inString || inBlockComment)
        {
            throw new InvalidOperationException("The schema script contains an unterminated string or block comment.");
        }

        AddStatement(statements, current);
        return statements;
    }

    private static void AddStatement(ICollection<string> statements, StringBuilder current)
    {
        var statement = current.ToString().Trim();
        current.Clear();
        if (statement.Length > 0)
        {
            statements.Add(statement);
        }
    }

    private static void MigrateBeforeInstall(OracleConnection connection, string prefix, string owner, int commandTimeout)
    {
        // Version 3: one value per (job, name). Versions 1-2 had a non-unique index on the same columns, which
        // also makes the new unique index fail with ORA-01408: keep the newest row of each duplicate, drop the old
        // index, and let the install script create the unique one.
        var parameterTable = prefix + "JOB_PARAMETER";
        var oldParameterIndex = "IX_" + prefix + "JOB_PARAMETER_JOB_NAME";
        if (ObjectExists(connection, "TABLE", parameterTable, owner, commandTimeout)
            && ObjectExists(connection, "INDEX", oldParameterIndex, owner, commandTimeout))
        {
            connection.Execute(
                $@"DELETE FROM {parameterTable} p
                   WHERE EXISTS (SELECT 1 FROM {parameterTable} n
                                 WHERE n.JOB_ID = p.JOB_ID AND n.NAME = p.NAME AND n.ID > p.ID)",
                commandTimeout: commandTimeout);
            ExecuteDdl(connection, $"DROP INDEX {oldParameterIndex}", commandTimeout, 1418);
        }

        // Version 3: server ids up to 200 chars (were 100), lock resources up to 255 (were 100).
        Widen(connection, prefix + "SERVER", "ID", 200, owner, commandTimeout);
        Widen(connection, prefix + "DISTRIBUTED_LOCK", "RESOURCE_NAME", 255, owner, commandTimeout);

        if (ObjectExists(connection, "TABLE", prefix + "DISTRIBUTED_LOCK", owner, commandTimeout))
        {
            MigrateFromVersionOne(connection, prefix, owner, commandTimeout);
        }
    }

    private static void Widen(
        OracleConnection connection,
        string tableName,
        string columnName,
        int length,
        string owner,
        int commandTimeout)
    {
        var current = connection.ExecuteScalar<int?>(
            @"SELECT CHAR_LENGTH FROM ALL_TAB_COLUMNS
              WHERE OWNER = :pOwner AND TABLE_NAME = :pTable AND COLUMN_NAME = :pColumn",
            new { pOwner = owner.ToUpperInvariant(), pTable = tableName.ToUpperInvariant(), pColumn = columnName },
            commandTimeout: commandTimeout);

        if (current is not null && current < length)
        {
            ExecuteDdl(connection, $"ALTER TABLE {tableName} MODIFY ({columnName} NVARCHAR2({length}))", commandTimeout);
        }
    }

    private static void MigrateFromVersionOne(OracleConnection connection, string prefix, string owner, int commandTimeout)
    {
        // 1.0.3 (version 1) had no lock owner and no lease: add both, as upstream 1.0.4 does.
        var lockTable = prefix + "DISTRIBUTED_LOCK";
        if (!ColumnExists(connection, lockTable, "OWNER_ID", owner, commandTimeout))
        {
            ExecuteDdl(connection, $"ALTER TABLE {lockTable} ADD OWNER_ID NVARCHAR2(36)", commandTimeout, 1430);
            connection.Execute(
                $"UPDATE {lockTable} SET OWNER_ID = RAWTOHEX(SYS_GUID()) WHERE OWNER_ID IS NULL",
                commandTimeout: commandTimeout);
            ExecuteDdl(connection, $"ALTER TABLE {lockTable} MODIFY OWNER_ID NOT NULL", commandTimeout, 1442);
        }

        if (!ColumnExists(connection, lockTable, "EXPIRE_AT", owner, commandTimeout))
        {
            ExecuteDdl(connection, $"ALTER TABLE {lockTable} ADD EXPIRE_AT TIMESTAMP(7)", commandTimeout, 1430);
            connection.Execute(
                $"UPDATE {lockTable} SET EXPIRE_AT = CREATED_AT WHERE EXPIRE_AT IS NULL",
                commandTimeout: commandTimeout);
            ExecuteDdl(connection, $"ALTER TABLE {lockTable} MODIFY EXPIRE_AT NOT NULL", commandTimeout, 1442);
        }
    }

    private static void SetSchemaVersion(OracleConnection connection, string prefix, int commandTimeout)
    {
        connection.Execute(
            $@"MERGE INTO {prefix}HASH h
               USING (SELECT :pKey KEY_NAME, 'Version' FIELD FROM DUAL) source
               ON (h.KEY_NAME = source.KEY_NAME AND h.FIELD = source.FIELD)
               WHEN MATCHED THEN UPDATE SET h.VALUE = :pValue, h.EXPIRE_AT = NULL
               WHEN NOT MATCHED THEN INSERT (ID, KEY_NAME, FIELD, VALUE, EXPIRE_AT)
                 VALUES ({prefix}HASH_SEQ.NEXTVAL, :pKey, 'Version', :pValue, NULL)",
            new { pKey = SchemaVersionKey, pValue = CurrentSchemaVersion.ToString(System.Globalization.CultureInfo.InvariantCulture) },
            commandTimeout: commandTimeout);
    }

    private static void VerifySchema(
        OracleConnection connection,
        string prefix,
        string owner,
        int commandTimeout)
    {
        var missing = _requiredTables
            .Where(name => !ObjectExists(connection, "TABLE", prefix + name, owner, commandTimeout))
            .Select(name => prefix + name)
            .Concat(_requiredSequences
                .Where(name => !ObjectExists(connection, "SEQUENCE", prefix + name, owner, commandTimeout))
                .Select(name => prefix + name))
            .ToArray();

        if (missing.Length > 0)
        {
            throw new InvalidOperationException($"Oracle schema installation is incomplete. Missing: {string.Join(", ", missing)}.");
        }
    }

    private static bool ObjectExists(
        OracleConnection connection,
        string objectType,
        string objectName,
        string owner,
        int commandTimeout)
    {
        return connection.ExecuteScalar<int>(
            @"SELECT COUNT(*) FROM ALL_OBJECTS
              WHERE OWNER = :pOwner AND OBJECT_TYPE = :pObjectType AND OBJECT_NAME = :pObjectName",
            new { pOwner = owner.ToUpperInvariant(), pObjectType = objectType, pObjectName = objectName.ToUpperInvariant() },
            commandTimeout: commandTimeout) > 0;
    }

    private static bool ColumnExists(
        OracleConnection connection,
        string tableName,
        string columnName,
        string owner,
        int commandTimeout)
    {
        return connection.ExecuteScalar<int>(
            @"SELECT COUNT(*) FROM ALL_TAB_COLUMNS
              WHERE OWNER = :pOwner AND TABLE_NAME = :pTable AND COLUMN_NAME = :pColumn",
            new { pOwner = owner.ToUpperInvariant(), pTable = tableName.ToUpperInvariant(), pColumn = columnName },
            commandTimeout: commandTimeout) > 0;
    }

    private static string CurrentSchema(OracleConnection connection, int commandTimeout)
    {
        return connection.ExecuteScalar<string>(
            "SELECT SYS_CONTEXT('USERENV', 'CURRENT_SCHEMA') FROM DUAL",
            commandTimeout: commandTimeout)
            ?? throw new InvalidOperationException("Oracle did not return a current schema.");
    }

    private static void SetCurrentSchema(OracleConnection connection, string? schema, int commandTimeout)
    {
        if (schema is null)
        {
            return;
        }

        using var command = connection.CreateCommand();
        command.CommandText = $"ALTER SESSION SET CURRENT_SCHEMA = {OracleIdentifier.Validate(schema, nameof(schema))}";
        command.CommandTimeout = commandTimeout;
        command.ExecuteNonQuery();
    }

    private static void ExecuteDdl(
        OracleConnection connection,
        string statement,
        int commandTimeout,
        params int[] allowedErrorNumbers)
    {
        try
        {
            using var command = connection.CreateCommand();
            command.CommandText = statement;
            command.CommandTimeout = commandTimeout;
            command.ExecuteNonQuery();
        }
        catch (OracleException ex) when (allowedErrorNumbers.Contains(ex.Number))
        {
            // The desired idempotent end-state already exists (or is already absent for drops).
        }
    }

    private static void EnsureOpen(OracleConnection connection)
    {
        if (connection.State != System.Data.ConnectionState.Open)
        {
            throw new InvalidOperationException("The Oracle connection must be open.");
        }
    }

    private static string LoadInstallScript()
    {
        const string ResourceName = "Hangfire.Oracle.Core.Scripts.Install.sql";
        using var stream = typeof(OracleSchemaManager).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Could not find embedded resource '{ResourceName}'.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}

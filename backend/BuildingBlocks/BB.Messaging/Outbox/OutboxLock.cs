namespace BB.Messaging.Outbox;

/// <summary>
/// The single row of OUTBOX_LOCK. The outbox publisher of every pod locks it (<c>FOR UPDATE NOWAIT</c>) for the length
/// of a round, so only one pod of a service sends outbox rows at a time and the per-key order holds (round-2 A-01).
/// <see cref="LockedBy"/> and <see cref="LockedAtUtc"/> only tell an operator which pod sent last.
/// </summary>
public sealed class OutboxLock
{
    /// <summary>Id of the one row, seeded by the migration that adds the table.</summary>
    public const int SingletonId = 1;

    public OutboxLock(int id) => Id = id;

    public int Id { get; private set; }

    /// <summary>Host name of the pod that sent the last round.</summary>
    public string? LockedBy { get; private set; }

    /// <summary>When that round started.</summary>
    public DateTime? LockedAtUtc { get; private set; }
}

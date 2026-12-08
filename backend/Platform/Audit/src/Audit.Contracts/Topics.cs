namespace Audit.Contracts;

/// <summary>Kafka topics of the Audit service. Producers and consumers reference these constants, never a string copy.</summary>
public static class Topics
{
    /// <summary>
    /// Data changes recorded by every service through <c>Platform.Audit.Client</c>: <see cref="Events.AuditEntryRecorded"/>.
    /// Key = <c>{Service}/{EntityType}/{EntityId}</c> (<see cref="Events.AuditEntryRecorded.MessageKey"/>), so the changes of
    /// one record stay in order. Not compacted: every entry is kept until Audit has stored it. Consumer: Audit.
    /// </summary>
    public const string Entries = "audit.entries.v1";
}

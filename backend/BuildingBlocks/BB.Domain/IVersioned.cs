namespace BB.Domain;

/// <summary>
/// An aggregate that people edit in forms (round-2 B-01, optimistic concurrency). <see cref="Version"/> starts at 1 and
/// goes up by one with every change a user makes; it is the row's concurrency token (<c>ROW_VERSION</c>), so the
/// <c>UPDATE</c> only succeeds while the row still has the version that was read. The client sends back the version it
/// showed; <see cref="Concurrency.Check"/> turns a stale one into 409 before anything is changed.
/// </summary>
public interface IVersioned
{
    long Version { get; }
}

/// <summary>The optimistic-concurrency check every update use case runs first (round-2 B-01).</summary>
public static class Concurrency
{
    public const string ConflictCode = "Concurrency.Conflict";
    public const string VersionRequiredCode = "Concurrency.VersionRequired";

    /// <summary>The 409 a stale edit gets (the same text as a lost race at save time).</summary>
    public static readonly Error Conflict = Error.Conflict(
        ConflictCode,
        "Someone else changed this record after you opened it. Reload it to see their change, then make yours again.");

    /// <summary>
    /// Success when <paramref name="expectedVersion"/> is the entity's current version; 400 when the client sent none
    /// (0 or less); 409 when someone saved in between.
    /// </summary>
    public static Result Check(IVersioned entity, long? expectedVersion)
    {
        ArgumentNullException.ThrowIfNull(entity);
        if (expectedVersion is not > 0)
        {
            return Result.Failure(Error.Validation(VersionRequiredCode, "Send the version of the record you are changing.", "version"));
        }

        return expectedVersion == entity.Version ? Result.Success() : Result.Failure(Conflict);
    }
}

namespace BB.Application.Realtime;

/// <summary>The kinds of change a realtime message carries (<see cref="IRealtimeNotifier"/>). Clients treat all of them as "refetch".</summary>
public static class RealtimeKind
{
    public const string Created = "Created";
    public const string Updated = "Updated";
    public const string Deleted = "Deleted";

    /// <summary>Something changed without a single entity to name (e.g. a republish of every row).</summary>
    public const string Changed = "Changed";

    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.Ordinal) { Created, Updated, Deleted, Changed };
}

using System.Collections.Concurrent;
using System.Collections.Frozen;
using AuthZ.Contracts.Events;

namespace Platform.Authorization.Client.Cache;

/// <summary>
/// The effective permissions of every user, in memory, filled by <see cref="SnapshotConsumer"/> from the compacted topic
/// <c>authz.effective-permissions.v1</c>. Not <see cref="IsReady"/> until the whole topic has been read once: until
/// then nobody has any permission (fail closed). Thread-safe.
/// </summary>
public sealed class PermissionCache
{
    private static readonly IReadOnlySet<string> None = FrozenSet<string>.Empty;

    private readonly ConcurrentDictionary<Guid, Entry> _entries = new();
    private volatile bool _ready;

    /// <summary>True once the topic was read up to its end at startup.</summary>
    public bool IsReady => _ready;

    /// <summary>Number of users with a snapshot.</summary>
    public int Count => _entries.Count;

    public void MarkReady() => _ready = true;

    private long _caughtUpTicks;

    /// <summary>
    /// Last time the snapshot consumer was confirmed at the end of every partition (round-2 A-06); null before the
    /// first time. Readiness turns 503 when it is older than <see cref="PermissionCacheOptions.StaleAfter"/>.
    /// </summary>
    public DateTimeOffset? LastCaughtUpUtc
    {
        get
        {
            var ticks = Interlocked.Read(ref _caughtUpTicks);
            return ticks == 0 ? null : new DateTimeOffset(ticks, TimeSpan.Zero);
        }
    }

    public void MarkCaughtUp(DateTimeOffset nowUtc) => Interlocked.Exchange(ref _caughtUpTicks, nowUtc.UtcTicks);

    /// <summary>Stores a snapshot unless a newer version of the same user is already here. Returns true when stored.</summary>
    public bool Apply(EffectivePermissionsSnapshot snapshot)
    {
        var entry = new Entry(snapshot.Version, snapshot.Permissions.ToFrozenSet(StringComparer.Ordinal));
        var stored = true;
        _entries.AddOrUpdate(
            snapshot.UserId,
            entry,
            (_, existing) =>
            {
                stored = existing.Version <= entry.Version;
                return stored ? entry : existing;
            });
        return stored;
    }

    /// <summary>A tombstone (no value) for the user: forget them.</summary>
    public void Remove(Guid userId) => _entries.TryRemove(userId, out _);

    /// <summary>The user's permissions; null when there is no snapshot for the user (an unknown user has none).</summary>
    public IReadOnlySet<string>? Get(Guid userId) => _entries.TryGetValue(userId, out var entry) ? entry.Permissions : null;

    /// <summary>The user's permissions, empty for an unknown user or while not ready.</summary>
    public IReadOnlySet<string> GetOrEmpty(Guid userId) => IsReady ? Get(userId) ?? None : None;

    /// <summary>Version of the user's snapshot here; 0 when none.</summary>
    public long GetVersion(Guid userId) => _entries.TryGetValue(userId, out var entry) ? entry.Version : 0;

    private sealed record Entry(long Version, IReadOnlySet<string> Permissions);
}

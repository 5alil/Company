using System.Collections.Concurrent;
using System.Collections.Frozen;
using Notification.Contracts;
using Notification.Contracts.Events;

namespace Notification.Api.Topics;

/// <summary>
/// Every realtime topic the services declared and the permissions it needs, in memory, filled by
/// <see cref="Messaging.Consumers.RealtimeTopicManifestsConsumer"/> from the compacted manifest topic. Not
/// <see cref="IsReady"/> until that topic was read to its end once: until then every topic is unknown (fail closed).
/// Thread-safe.
/// </summary>
public sealed class RealtimeTopicCatalog
{
    private readonly ConcurrentDictionary<string, RealtimeTopicManifest> _manifests = new(StringComparer.Ordinal);
    private readonly Lock _gate = new();
    private volatile FrozenDictionary<string, IReadOnlyList<string>> _topics = FrozenDictionary<string, IReadOnlyList<string>>.Empty;
    private volatile bool _ready;

    /// <summary>True once the manifest topic was read up to its end at startup.</summary>
    public bool IsReady => _ready;

    public int ServiceCount => _manifests.Count;

    public int TopicCount => _topics.Count;

    public void MarkReady() => _ready = true;

    /// <summary>
    /// Replaces the topics of the manifest's service. Topics that do not belong to the service (<c>{service}.…</c>) or
    /// have no permission are dropped: one service cannot open another service's topic.
    /// </summary>
    /// <returns>The topics dropped, empty when the manifest was clean.</returns>
    public IReadOnlyList<string> Apply(RealtimeTopicManifest manifest)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        if (!RealtimeTopicName.IsValidService(manifest.Service))
        {
            throw new ArgumentException($"'{manifest.Service}' is not a service name.", nameof(manifest));
        }

        var rejected = (manifest.Topics ?? [])
            .Where(t => !RealtimeTopicName.BelongsTo(t.Topic, manifest.Service) || t.Permissions is not { Count: > 0 } || t.Permissions.Any(string.IsNullOrWhiteSpace))
            .Select(t => t.Topic)
            .ToList();
        var accepted = manifest with { Topics = [.. (manifest.Topics ?? []).Where(t => !rejected.Contains(t.Topic))] };
        lock (_gate)
        {
            _manifests[manifest.Service] = accepted;
            Rebuild();
        }

        return rejected;
    }

    /// <summary>A tombstone (no value) for the service: forget its topics.</summary>
    public void Remove(string service)
    {
        lock (_gate)
        {
            if (_manifests.TryRemove(service, out _))
            {
                Rebuild();
            }
        }
    }

    /// <summary>The permissions of <paramref name="topic"/> (any one is enough); null when no service declares it or while not ready.</summary>
    public IReadOnlyList<string>? PermissionsOf(string topic) =>
        IsReady && _topics.TryGetValue(topic, out var permissions) ? permissions : null;

    private void Rebuild() =>
        _topics = _manifests.Values
            .SelectMany(m => m.Topics)
            .GroupBy(t => t.Topic, StringComparer.Ordinal)
            .ToFrozenDictionary(g => g.Key, g => (IReadOnlyList<string>)[.. g.SelectMany(t => t.Permissions).Distinct(StringComparer.Ordinal)], StringComparer.Ordinal);
}

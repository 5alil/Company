using BB.Application.Messaging;
using BB.Application.Realtime;
using Notification.Contracts;
using Notification.Contracts.Events;
using Platform.Notification.Client.Topics;

namespace Platform.Notification.Client.Outbox;

/// <summary>
/// <see cref="IRealtimeNotifier"/> over the service's transactional outbox: the <see cref="RealtimeChange"/> becomes an
/// OUTBOX_MESSAGES row for <see cref="RealtimeTopics.Changes"/> in the unit of work of the change, so it commits or rolls
/// back with it (decision D5). The service's outbox publisher sends it to Kafka, with the current trace.
/// </summary>
/// <remarks>
/// Same idea as <c>Platform.Audit.Client</c>'s <c>AuditOutboxWriter</c>, but through <see cref="IOutbox"/>: the audit
/// writer runs inside a SaveChanges interceptor and must use the context being saved, while this one is called by a
/// handler, whose unit of work is the scoped DbContext that <see cref="IOutbox"/> is bound to.
/// </remarks>
internal sealed class RealtimeOutboxNotifier(RealtimeTopicsRegistry registry, IOutbox outbox, TimeProvider timeProvider) : IRealtimeNotifier
{
    public void Changed(string topic, string entityType, string? entityId, string kind, Guid? userId = null)
    {
        if (!registry.IsDeclared(topic))
        {
            throw new InvalidOperationException(
                $"Realtime topic '{topic}' is not declared by {registry.Service}. Declare it in AddPlatformRealtime(...).");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(entityType);
        if (!RealtimeKind.All.Contains(kind))
        {
            throw new ArgumentException($"'{kind}' is not a realtime kind ({string.Join(", ", RealtimeKind.All)}).", nameof(kind));
        }

        var change = new RealtimeChange(topic, entityType, entityId, kind, userId, timeProvider.GetUtcNow());
        outbox.Enqueue(RealtimeTopics.Changes, RealtimeChange.MessageKey(topic, entityId), change);
    }
}

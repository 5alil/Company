using System.Text.Json;
using BB.Application.Messaging;
using Microsoft.EntityFrameworkCore;

namespace BB.Messaging.Outbox;

/// <summary>
/// <see cref="IOutbox"/> over the service's own DbContext: adds an OUTBOX_MESSAGES row to the same (scoped)
/// context the use case writes to, so the use case's single SaveChanges commits both in one transaction.
/// The row keeps the current trace (<see cref="System.Diagnostics.Activity.Current"/>), which the publisher sends on.
/// </summary>
internal sealed class EfOutbox<TDbContext>(TDbContext db, TimeProvider timeProvider) : IOutbox
    where TDbContext : DbContext
{
    public void Enqueue<TEvent>(string topic, string key, TEvent integrationEvent)
        where TEvent : class
    {
        var payload = JsonSerializer.Serialize(integrationEvent, MessageHeaders.JsonOptions);
        var message = OutboxMessage.Create(
            topic, key, typeof(TEvent).Name, payload, timeProvider.GetUtcNow().UtcDateTime, MessageHeaders.CurrentTraceParent());
        db.Set<OutboxMessage>().Add(message);
    }
}

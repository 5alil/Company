using System.Text.Json;
using BB.Application.Messaging;
using Microsoft.EntityFrameworkCore;

namespace BB.Messaging.Outbox;

/// <summary>
/// <see cref="IOutbox"/> over the service's own DbContext: adds an OUTBOX_MESSAGES row to the same (scoped)
/// context the use case writes to, so the use case's single SaveChanges commits both in one transaction.
/// </summary>
internal sealed class EfOutbox<TDbContext>(TDbContext db, TimeProvider timeProvider) : IOutbox
    where TDbContext : DbContext
{
    public void Enqueue<TEvent>(string topic, string key, TEvent integrationEvent)
        where TEvent : class
    {
        var payload = JsonSerializer.Serialize(integrationEvent, MessageHeaders.JsonOptions);
        var message = OutboxMessage.Create(topic, key, typeof(TEvent).Name, payload, timeProvider.GetUtcNow().UtcDateTime);
        db.Set<OutboxMessage>().Add(message);
    }
}

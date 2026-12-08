namespace BB.Application.Messaging;

/// <summary>
/// Transactional outbox: an integration event added here is stored in the service's own database, in the same
/// transaction as the use case's changes (it is saved by the next <c>SaveChanges</c>). A background publisher then
/// sends it to the message broker. So an event is published if and only if the change was committed.
/// </summary>
public interface IOutbox
{
    /// <summary>Queues <paramref name="integrationEvent"/> for <paramref name="topic"/>.</summary>
    /// <param name="topic">Broker topic, taken from the publishing service's <c>*.Contracts</c>.</param>
    /// <param name="key">Partition key. Events with the same key (e.g. the aggregate id) are delivered in order.</param>
    /// <param name="integrationEvent">Event record from <c>*.Contracts</c>; its type name becomes the event type.</param>
    void Enqueue<TEvent>(string topic, string key, TEvent integrationEvent)
        where TEvent : class;
}

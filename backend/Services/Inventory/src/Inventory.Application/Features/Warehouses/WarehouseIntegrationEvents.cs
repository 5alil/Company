using BB.Application.Messaging;
using Inventory.Contracts;
using Inventory.Contracts.IntegrationEvents;
using Inventory.Domain.Warehouses;

namespace Inventory.Application.Features.Warehouses;

/// <summary>
/// Queues the warehouse integration events (Inventory.Contracts) in the outbox. Key = warehouse id: all events of
/// one warehouse go to the same Kafka partition, so consumers see them in the order they happened.
/// </summary>
internal static class WarehouseIntegrationEvents
{
    public static void EnqueueCreated(this IOutbox outbox, Warehouse w, DateTime nowUtc) =>
        outbox.Enqueue(Topics.Warehouses, w.Id.ToString(), new WarehouseCreated(w.Id.Value, w.Code, w.Name, w.Location, nowUtc));

    public static void EnqueueUpdated(this IOutbox outbox, Warehouse w, DateTime nowUtc) =>
        outbox.Enqueue(Topics.Warehouses, w.Id.ToString(), new WarehouseUpdated(w.Id.Value, w.Code, w.Name, w.Location, nowUtc));

    public static void EnqueueDeleted(this IOutbox outbox, Warehouse w, DateTime nowUtc) =>
        outbox.Enqueue(Topics.Warehouses, w.Id.ToString(), new WarehouseDeleted(w.Id.Value, w.Code, nowUtc));
}

namespace Inventory.Contracts;

/// <summary>Kafka topics published by the Inventory service. Consumers reference these constants, never a string copy.</summary>
public static class Topics
{
    /// <summary>
    /// Warehouse lifecycle events: <see cref="IntegrationEvents.WarehouseCreated"/>, <see cref="IntegrationEvents.WarehouseUpdated"/>,
    /// <see cref="IntegrationEvents.WarehouseDeleted"/>. Message key = warehouse id, so one warehouse's events stay in order.
    /// </summary>
    public const string Warehouses = "inventory.warehouses.v1";
}

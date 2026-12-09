using Inventory.Application.Features.Warehouses;
using Platform.Notification.Client.Topics;

namespace Inventory.Api.Permissions;

/// <summary>
/// Realtime topics of the Inventory service and who may subscribe (docs/CACHING-REALTIME-PLAN.md §6, decision D12): the
/// same permissions as the reads they refresh. Published to Notification at startup.
/// </summary>
public static class InventoryRealtimeTopics
{
    public const string Service = "inventory";

    public static void Declare(RealtimeTopicsRegistry topics) => topics
        .Topic(WarehouseRealtime.Topic, InventoryPermissions.WarehousesView, InventoryPermissions.WarehousesManage);
}

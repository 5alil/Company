using Platform.Notification.Client.Topics;
using Sales.Application.Features.Warehouses;

namespace Sales.Api.Permissions;

/// <summary>
/// Realtime topics of the Sales service and who may subscribe (docs/CACHING-REALTIME-PLAN.md §6, decision D12): the
/// same permissions as the reads they refresh (<c>GET /warehouses</c> needs <see cref="SalesPermissions.CustomersView"/>).
/// Published to Notification at startup.
/// </summary>
public static class SalesRealtimeTopics
{
    public const string Service = "sales";

    public static void Declare(RealtimeTopicsRegistry topics) => topics
        .Topic(WarehouseRealtime.Topic, SalesPermissions.CustomersView);
}

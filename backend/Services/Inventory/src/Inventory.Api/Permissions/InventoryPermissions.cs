using Platform.Authorization.Client.Manifest;

namespace Inventory.Api.Permissions;

/// <summary>Permission codes declared by the Inventory service (<c>Module.Resource.Action</c>), same strings as the frontend.</summary>
public static class InventoryPermissions
{
    public const string Service = "Inventory";

    public const string WarehousesView = "Inventory.Warehouses.View";
    public const string WarehousesManage = "Inventory.Warehouses.Manage";

    /// <summary>The manifest of this service: codes with their English and Arabic names.</summary>
    public static void Declare(PermissionsRegistry registry) => registry
        .ForService(Service)
        .Add(WarehousesView, "View warehouses", "عرض المستودعات",
            "List and open warehouses.", "عرض قائمة المستودعات وفتح بياناتها.")
        .Add(WarehousesManage, "Manage warehouses", "إدارة المستودعات",
            "Create, change and delete warehouses, and republish their events.",
            "إنشاء المستودعات وتعديلها وحذفها، وإعادة نشر أحداثها.");
}

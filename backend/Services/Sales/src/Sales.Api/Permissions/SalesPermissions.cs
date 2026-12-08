using Platform.Authorization.Client.Manifest;

namespace Sales.Api.Permissions;

/// <summary>Permission codes declared by the Sales service (<c>Module.Resource.Action</c>), same strings as the frontend.</summary>
public static class SalesPermissions
{
    public const string Service = "Sales";

    public const string CustomersView = "Sales.Customers.View";
    public const string CustomersManage = "Sales.Customers.Manage";

    /// <summary>The manifest of this service: codes with their English and Arabic names.</summary>
    public static void Declare(PermissionsRegistry registry) => registry
        .ForService(Service)
        .Add(CustomersView, "View customers", "عرض العملاء",
            "List and open customers.", "عرض قائمة العملاء وفتح بياناتهم.")
        .Add(CustomersManage, "Manage customers", "إدارة العملاء",
            "Create, change and delete customers.", "إنشاء العملاء وتعديلهم وحذفهم.");
}

using Platform.Authorization.Client.Manifest;

namespace AuthZ.Api.Permissions;

/// <summary>Permission codes declared by the Authorization service (<c>Module.Resource.Action</c>), same strings as the frontend.</summary>
public static class AuthorizationPermissions
{
    public const string Service = "Authorization";

    public const string CatalogView = "Authorization.Catalog.View";
    public const string RolesView = "Authorization.Roles.View";
    public const string RolesManage = "Authorization.Roles.Manage";
    public const string UserRolesManage = "Authorization.UserRoles.Manage";

    /// <summary>The manifest of this service: codes with their English and Arabic names.</summary>
    public static void Declare(PermissionsRegistry registry) => registry
        .ForService(Service)
        .Add(CatalogView, "View the permission catalog", "عرض دليل الصلاحيات",
            "See every service and the permissions it declares.", "عرض كل خدمة والصلاحيات التي تعلنها.")
        .Add(RolesView, "View roles", "عرض الأدوار",
            "See roles, their permissions, their users, and a user's effective permissions.",
            "عرض الأدوار وصلاحياتها ومستخدميها، والصلاحيات الفعلية لمستخدم.")
        .Add(RolesManage, "Manage roles", "إدارة الأدوار",
            "Create, change and delete roles.", "إنشاء الأدوار وتعديلها وحذفها.")
        .Add(UserRolesManage, "Manage user roles", "إدارة أدوار المستخدمين",
            "Assign roles to users and remove them.", "إسناد الأدوار إلى المستخدمين وسحبها منهم.");
}

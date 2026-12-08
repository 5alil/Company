using Platform.Authorization.Client.Manifest;

namespace Identity.Api.Authorization;

/// <summary>Permission codes declared by the Identity service (<c>Module.Resource.Action</c>), same strings as the frontend.</summary>
public static class IdentityPermissions
{
    public const string Service = "Identity";

    public const string UsersView = "Identity.Users.View";
    public const string UsersManage = "Identity.Users.Manage";
    public const string SessionsManage = "Identity.Sessions.Manage";

    /// <summary>The manifest of this service: codes with their English and Arabic names.</summary>
    public static void Declare(PermissionsRegistry registry) => registry
        .ForService(Service)
        .Add(UsersView, "View users", "عرض المستخدمين",
            "List and open user accounts.", "عرض قائمة حسابات المستخدمين وفتح بياناتها.")
        .Add(UsersManage, "Manage users", "إدارة المستخدمين",
            "Create, change, disable and enable users, reset passwords and end lockouts.",
            "إنشاء المستخدمين وتعديلهم وتعطيلهم وتفعيلهم، وإعادة تعيين كلمات المرور وفك القفل.")
        .Add(SessionsManage, "Manage sessions", "إدارة الجلسات",
            "See a user's sessions and end them.", "عرض جلسات المستخدم وإنهاؤها.");
}

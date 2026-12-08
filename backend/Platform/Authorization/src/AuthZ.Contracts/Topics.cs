namespace AuthZ.Contracts;

/// <summary>Kafka topics of the Authorization service. Producers and consumers reference these constants, never a string copy.</summary>
public static class Topics
{
    /// <summary>
    /// <see cref="Events.PermissionsManifest"/>: the permissions a service declares, published by every service at startup
    /// (<c>Platform.Authorization.Client</c>). Key = service name. Compacted: the latest manifest of every service stays.
    /// Consumer: Authorization.
    /// </summary>
    public const string PermissionManifests = "authz.permission-manifests.v1";

    /// <summary>
    /// <see cref="Events.EffectivePermissionsSnapshot"/>: everything a user may do, published by Authorization after every
    /// access change. Key = user id. Compacted: the latest snapshot of every user stays, so a service that reads the topic
    /// from the beginning knows every user's permissions. Consumers: every service and Web.Bff.
    /// </summary>
    public const string EffectivePermissions = "authz.effective-permissions.v1";
}

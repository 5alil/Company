namespace AuthZ.Contracts.Events;

/// <summary>One permission of a <see cref="PermissionsManifest"/>, with the names the admin console shows.</summary>
/// <param name="Code"><c>Module.Resource.Action</c>, e.g. <c>Sales.Customers.View</c>.</param>
public sealed record PermissionDefinition(
    string Code, string DisplayNameEn, string DisplayNameAr, string? DescriptionEn = null, string? DescriptionAr = null);

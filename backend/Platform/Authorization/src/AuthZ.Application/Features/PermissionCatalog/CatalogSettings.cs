namespace AuthZ.Application.Features.PermissionCatalog;

/// <summary>Settings of the "AuthZ:Catalog" section.</summary>
public sealed class CatalogSettings
{
    /// <summary>
    /// Services that should have sent their permission manifest (for example <c>Sales</c>, <c>Inventory</c>). The admin
    /// overview lists those whose manifest has not arrived yet: their permissions cannot be put in a role until it does.
    /// </summary>
    public List<string> ExpectedServices { get; set; } = [];
}

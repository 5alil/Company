namespace AuthZ.Domain.PermissionCatalog;

/// <summary>Repository for the PermissionCatalog aggregate (one per service, with its permissions).</summary>
public interface IPermissionCatalogRepository
{
    Task<PermissionCatalog?> GetAsync(string service, CancellationToken cancellationToken);

    Task<IReadOnlyList<PermissionCatalog>> ListAsync(CancellationToken cancellationToken);

    /// <summary>Codes an admin may put in a role: declared by a service and not deprecated.</summary>
    Task<IReadOnlySet<string>> GetActiveCodesAsync(CancellationToken cancellationToken);

    void Add(PermissionCatalog catalog);
}

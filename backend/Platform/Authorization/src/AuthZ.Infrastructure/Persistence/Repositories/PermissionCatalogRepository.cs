using AuthZ.Domain.PermissionCatalog;
using Microsoft.EntityFrameworkCore;
using Catalog = AuthZ.Domain.PermissionCatalog.PermissionCatalog;

namespace AuthZ.Infrastructure.Persistence.Repositories;

/// <summary>Loads whole catalogs (a service with its permissions). Catalogs are small: filters run in memory.</summary>
internal sealed class PermissionCatalogRepository(AuthZDbContext db) : IPermissionCatalogRepository
{
    public Task<Catalog?> GetAsync(string service, CancellationToken cancellationToken) =>
        db.Catalogs.FirstOrDefaultAsync(c => c.Id == service, cancellationToken);

    public async Task<IReadOnlyList<Catalog>> ListAsync(CancellationToken cancellationToken) =>
        await db.Catalogs.ToListAsync(cancellationToken);

    public async Task<IReadOnlySet<string>> GetActiveCodesAsync(CancellationToken cancellationToken) =>
        (await db.Catalogs.AsNoTracking().ToListAsync(cancellationToken))
            .SelectMany(c => c.Permissions)
            .Where(p => !p.IsDeprecated)
            .Select(p => p.Code)
            .ToHashSet(StringComparer.Ordinal);

    public void Add(Catalog catalog) => db.Catalogs.Add(catalog);
}

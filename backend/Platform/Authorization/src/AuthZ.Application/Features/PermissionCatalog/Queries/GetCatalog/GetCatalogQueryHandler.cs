using AuthZ.Domain.PermissionCatalog;

namespace AuthZ.Application.Features.PermissionCatalog.Queries.GetCatalog;

/// <summary>Handles <see cref="GetCatalogQuery"/>: services ordered by name, permissions by code.</summary>
public sealed class GetCatalogQueryHandler(IPermissionCatalogRepository catalogs)
{
    public async Task<IReadOnlyList<CatalogServiceDto>> Handle(GetCatalogQuery query, CancellationToken cancellationToken)
    {
        var all = await catalogs.ListAsync(cancellationToken);
        return
        [
            .. all.OrderBy(c => c.Service, StringComparer.Ordinal).Select(c => new CatalogServiceDto(
                c.Service,
                c.ManifestVersion,
                c.ManifestPublishedAtUtc,
                c.LastManifestReceivedAtUtc,
                [
                    .. c.Permissions
                        .Where(p => query.IncludeDeprecated || !p.IsDeprecated)
                        .OrderBy(p => p.Code, StringComparer.Ordinal)
                        .Select(p => new PermissionDto(
                            p.Code, c.Service, p.DisplayNameEn, p.DisplayNameAr, p.DescriptionEn, p.DescriptionAr, p.IsDeprecated, p.DeprecatedAtUtc)),
                ])),
        ];
    }
}

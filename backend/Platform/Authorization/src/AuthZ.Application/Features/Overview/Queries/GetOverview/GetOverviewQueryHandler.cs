using AuthZ.Application.Features.PermissionCatalog;
using AuthZ.Application.Features.UserAccess.Queries;
using AuthZ.Domain.PermissionCatalog;
using AuthZ.Domain.Roles;

namespace AuthZ.Application.Features.Overview.Queries.GetOverview;

/// <summary>
/// Handles <see cref="GetOverviewQuery"/>. Missing services are compared ignoring case, in the order of the settings.
/// </summary>
public sealed class GetOverviewQueryHandler(
    IPermissionCatalogRepository catalogs,
    IRoleRepository roles,
    IUserAccessReadStore users,
    CatalogSettings settings)
{
    public async Task<OverviewDto> Handle(GetOverviewQuery query, CancellationToken cancellationToken)
    {
        var services = (await catalogs.ListAsync(cancellationToken))
            .OrderBy(c => c.Service, StringComparer.Ordinal)
            .Select(c => new OverviewServiceDto(
                c.Service,
                c.Permissions.Count(p => !p.IsDeprecated),
                c.Permissions.Count(p => p.IsDeprecated),
                c.LastManifestReceivedAtUtc))
            .ToList();
        var known = services.Select(s => s.Service).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var missing = settings.ExpectedServices
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Select(s => s.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(s => !known.Contains(s))
            .ToList();

        var roleCount = (await roles.ListAsync(cancellationToken)).Count;
        var all = await users.ListAsync(null, null, 1, 1, cancellationToken);
        var waiting = await users.ListAsync(null, true, 1, Math.Clamp(query.WaitingUsers, 1, 20), cancellationToken);

        return new OverviewDto(all.TotalCount, roleCount, services.Count, waiting.TotalCount, waiting.Items, services, missing);
    }
}

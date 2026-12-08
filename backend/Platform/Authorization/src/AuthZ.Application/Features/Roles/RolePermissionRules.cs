using AuthZ.Domain.PermissionCatalog;
using AuthZ.Domain.PermissionCatalog.ValueObjects;
using AuthZ.Domain.Roles;
using BB.Domain;

namespace AuthZ.Application.Features.Roles;

/// <summary>
/// An admin may put in a role only permissions that a service declared and still declares. A deprecated permission a
/// role already holds may stay (so the role can still be edited), until an admin takes it out.
/// </summary>
internal static class RolePermissionRules
{
    public static async Task<Error[]> CheckAgainstCatalogAsync(
        IPermissionCatalogRepository catalogs, IEnumerable<string>? requested, IReadOnlyCollection<string> alreadyHeld, CancellationToken cancellationToken)
    {
        var codes = (requested ?? [])
            .Select(PermissionCode.Create)
            .Where(c => c.IsSuccess)
            .Select(c => c.Value.Value)
            .Where(c => !alreadyHeld.Contains(c))
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (codes.Count == 0)
        {
            return [];
        }

        var active = await catalogs.GetActiveCodesAsync(cancellationToken);
        return [.. codes.Where(c => !active.Contains(c)).Select(RoleErrors.PermissionUnknown)];
    }
}

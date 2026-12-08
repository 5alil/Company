using AuthZ.Application.Abstractions;
using AuthZ.Contracts.Events;
using AuthZ.Domain.PermissionCatalog;
using BB.Domain;
using Catalog = AuthZ.Domain.PermissionCatalog.PermissionCatalog;

namespace AuthZ.Application.IntegrationEventHandlers;

/// <summary>
/// Handles a <see cref="PermissionsManifest"/> published by a service: upserts that service's catalog (docs/AUTH-PLAN.md
/// §7). Snapshots do not change: they hold the permissions of roles, whatever the catalog says. Does not save: the
/// consumer saves once, with its inbox row.
/// </summary>
public sealed class PermissionsManifestReceivedHandler(IPermissionCatalogRepository catalogs, IClock clock)
{
    public async Task<Result<ManifestOutcome>> HandleAsync(PermissionsManifest manifest, CancellationToken cancellationToken)
    {
        var catalog = await catalogs.GetAsync(manifest.Service, cancellationToken);
        var isNew = catalog is null;
        if (catalog is null)
        {
            var created = Catalog.Create(manifest.Service);
            if (created.IsFailure)
            {
                return Result.Failure<ManifestOutcome>([.. created.Errors]);
            }

            catalog = created.Value;
        }

        var declarations = (manifest.Permissions ?? [])
            .Select(p => new PermissionDeclaration(p.Code, p.DisplayNameEn, p.DisplayNameAr, p.DescriptionEn, p.DescriptionAr))
            .ToList();
        var outcome = catalog.ApplyManifest(manifest.Version, manifest.PublishedAtUtc, declarations, clock.UtcNow);
        if (outcome.IsSuccess && isNew)
        {
            catalogs.Add(catalog);
        }

        return outcome;
    }
}

namespace AuthZ.Application.Features.PermissionCatalog;

/// <summary>A service and the permissions it declared, as shown by the catalog screen.</summary>
public sealed record CatalogServiceDto(
    string Service,
    string ManifestVersion,
    DateTime ManifestPublishedAtUtc,
    DateTime LastManifestReceivedAtUtc,
    IReadOnlyList<PermissionDto> Permissions);

/// <summary>A permission of the catalog. Deprecated: no longer declared by its service (still listed for review).</summary>
public sealed record PermissionDto(
    string Code,
    string Service,
    string DisplayNameEn,
    string DisplayNameAr,
    string? DescriptionEn,
    string? DescriptionAr,
    bool IsDeprecated,
    DateTime? DeprecatedAtUtc);

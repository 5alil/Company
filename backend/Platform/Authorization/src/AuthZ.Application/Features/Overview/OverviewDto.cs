using AuthZ.Application.Features.UserAccess;

namespace AuthZ.Application.Features.Overview;

/// <summary>The admin console's home page: counts, users waiting for access, and the services' manifests.</summary>
/// <param name="UserCount">Users known to Authorization (copied from Identity), active or not.</param>
/// <param name="RoleCount">Roles, system roles included.</param>
/// <param name="ServiceCount">Services whose manifest has arrived.</param>
/// <param name="UsersWithoutRoleCount">Users with no role: they can sign in but may do nothing (e.g. new SSO users).</param>
/// <param name="UsersWithoutRole">The first of them by user name (at most <see cref="GetOverview.GetOverviewQuery.WaitingUsers"/>).</param>
/// <param name="Services">Every service of the catalog, ordered by name.</param>
/// <param name="MissingServices">Expected services (<c>AuthZ:Catalog:ExpectedServices</c>) whose manifest has not arrived.</param>
public sealed record OverviewDto(
    int UserCount,
    int RoleCount,
    int ServiceCount,
    int UsersWithoutRoleCount,
    IReadOnlyList<UserSummaryDto> UsersWithoutRole,
    IReadOnlyList<OverviewServiceDto> Services,
    IReadOnlyList<string> MissingServices);

/// <summary>A service of the catalog: how many permissions it declares and when its last manifest arrived.</summary>
public sealed record OverviewServiceDto(string Service, int PermissionCount, int DeprecatedCount, DateTime LastManifestReceivedAtUtc);

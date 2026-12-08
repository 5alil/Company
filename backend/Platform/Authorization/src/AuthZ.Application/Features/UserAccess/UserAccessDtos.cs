namespace AuthZ.Application.Features.UserAccess;

/// <summary>A role as a reference (id and name).</summary>
public sealed record RoleRefDto(Guid Id, string Name);

/// <summary>A user as Authorization knows them (copy from Identity) with their roles: one row of a user picker.</summary>
public sealed record UserSummaryDto(
    Guid Id,
    string UserName,
    string Email,
    string DisplayName,
    bool IsActive,
    bool IsExternal,
    IReadOnlyList<RoleRefDto> Roles);

/// <summary>A role held by a user: who assigned it and when (<see cref="AssignedBy"/> null: seeded by the service).</summary>
public sealed record UserRoleDto(Guid Id, string Name, bool IsSystem, Guid? AssignedBy, DateTime AssignedAtUtc);

/// <summary>An effective permission and the roles that grant it.</summary>
public sealed record EffectivePermissionDto(string Code, IReadOnlyList<RoleRefDto> GrantedBy);

/// <summary>A user's access: roles, and the effective permissions they add up to (what services enforce).</summary>
/// <param name="PermissionsVersion">Version of the last snapshot published for the user (0: none yet).</param>
public sealed record UserAccessDto(
    Guid Id,
    string UserName,
    string Email,
    string DisplayName,
    bool IsActive,
    bool IsExternal,
    IReadOnlyList<UserRoleDto> Roles,
    IReadOnlyList<EffectivePermissionDto> EffectivePermissions,
    long PermissionsVersion);

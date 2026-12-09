using AuthZ.Domain.Roles;

namespace AuthZ.Application.Features.Roles;

/// <summary>A role with its permission codes and how many users hold it.</summary>
public sealed record RoleDto(
    Guid Id,
    string Name,
    string? Description,
    bool IsSystem,
    IReadOnlyList<string> Permissions,
    int UserCount,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc,
    long Version);

internal static class RoleMapping
{
    public static RoleDto ToDto(this Role role, int userCount) =>
        new(role.Id.Value, role.Name, role.Description, role.IsSystem, role.Permissions, userCount, role.CreatedAtUtc, role.UpdatedAtUtc, role.Version);
}

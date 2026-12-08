using Microsoft.AspNetCore.Authorization;

namespace Platform.Authorization.Client.Enforcement;

/// <summary>Authorization requirement: the user has at least one of <see cref="Permissions"/>.</summary>
public sealed class PermissionRequirement(IReadOnlyList<string> permissions) : IAuthorizationRequirement
{
    public IReadOnlyList<string> Permissions { get; } = permissions.Count > 0
        ? permissions
        : throw new ArgumentException("At least one permission is required.", nameof(permissions));

    public override string ToString() => $"Permission: {string.Join(" or ", Permissions)}";
}

using System.Security.Claims;
using BB.Security;
using Platform.Authorization.Client.Cache;

namespace Platform.Authorization.Client.Enforcement;

/// <summary>
/// Checks whether a signed-in user has a permission, from the local <see cref="PermissionCache"/> (no call per request).
/// Fail closed: no user id, no snapshot for the user, or a cache that is still loading → no permission.
/// </summary>
public interface IPermissionChecker
{
    /// <summary>False while the snapshot topic is still being read at startup.</summary>
    bool IsReady { get; }

    /// <summary>True when the user has at least one of <paramref name="permissions"/>.</summary>
    bool HasAny(ClaimsPrincipal user, IEnumerable<string> permissions);

    /// <summary>Every permission of the user (empty when unknown or while loading).</summary>
    IReadOnlySet<string> GetPermissions(ClaimsPrincipal user);
}

internal sealed class PermissionChecker(PermissionCache cache) : IPermissionChecker
{
    public bool IsReady => cache.IsReady;

    public bool HasAny(ClaimsPrincipal user, IEnumerable<string> permissions)
    {
        var granted = GetPermissions(user);
        return granted.Count > 0 && permissions.Any(granted.Contains);
    }

    public IReadOnlySet<string> GetPermissions(ClaimsPrincipal user) =>
        user.Identity?.IsAuthenticated == true && Guid.TryParse(user.FindFirst(TokenClaimTypes.Subject)?.Value, out var userId)
            ? cache.GetOrEmpty(userId)
            : new HashSet<string>();
}

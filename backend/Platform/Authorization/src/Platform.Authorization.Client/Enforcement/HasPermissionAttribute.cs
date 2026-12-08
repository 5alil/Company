using Microsoft.AspNetCore.Authorization;

namespace Platform.Authorization.Client.Enforcement;

/// <summary>
/// Declares the permission an endpoint requires (several: any one of them is enough). Usable as an attribute on a
/// handler, or through <see cref="PermissionEndpointExtensions.RequirePermission{TBuilder}"/> on minimal-API endpoints
/// and groups. It is also an <see cref="AuthorizeAttribute"/>, so a valid token is required first.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class HasPermissionAttribute(params string[] permissions) : AuthorizeAttribute, IAuthorizationRequirementData
{
    public IReadOnlyList<string> Permissions { get; } = permissions;

    public IEnumerable<IAuthorizationRequirement> GetRequirements()
    {
        yield return new PermissionRequirement(Permissions);
    }
}

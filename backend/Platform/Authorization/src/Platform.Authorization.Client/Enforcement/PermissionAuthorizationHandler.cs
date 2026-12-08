using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Logging;

namespace Platform.Authorization.Client.Enforcement;

/// <summary>
/// Authorization handler enforcing <see cref="PermissionRequirement"/> from the local cache. It never succeeds for an
/// unknown user, a user without the permission, or while the cache is cold: the request then gets <c>403</c>
/// (<c>401</c> when there is no valid token at all). Code checks permissions, never role names (decision D7).
/// </summary>
internal sealed class PermissionAuthorizationHandler(IPermissionChecker checker, ILogger<PermissionAuthorizationHandler> logger)
    : AuthorizationHandler<PermissionRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        if (checker.HasAny(context.User, requirement.Permissions))
        {
            context.Succeed(requirement);
        }
        else if (!checker.IsReady)
        {
            logger.LogWarning("Denied {Requirement}: the permission cache is still loading", requirement);
        }

        return Task.CompletedTask;
    }
}

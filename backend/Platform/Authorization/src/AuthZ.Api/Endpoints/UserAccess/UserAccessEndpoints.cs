using System.ComponentModel;
using AuthZ.Api.Permissions;
using AuthZ.Api.Requests;
using AuthZ.Application.Features;
using AuthZ.Application.Features.UserAccess;
using AuthZ.Application.Features.UserAccess.Commands.AssignRole;
using AuthZ.Application.Features.UserAccess.Commands.RemoveRole;
using AuthZ.Application.Features.UserAccess.Queries.GetUserAccess;
using AuthZ.Application.Features.UserAccess.Queries.ListUsers;
using BB.Application.Paging;
using BB.Web;
using BB.Web.Idempotency;
using Microsoft.AspNetCore.Http.HttpResults;
using Platform.Authorization.Client.Enforcement;

namespace AuthZ.Api.Endpoints.UserAccess;

/// <summary>
/// Users and their roles (phase 4 admin console): user picker, "users with no role", assign / remove roles, and the
/// read-only view of a user's effective permissions. There are no direct user permissions (decision D8).
/// </summary>
public static class UserAccessEndpoints
{
    public static IEndpointRouteBuilder MapUserAccessEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/users").WithTags("User roles");

        group.MapGet("/", ListUsers)
            .WithName("ListUserAccess")
            .WithSummary("List users with their roles")
            .WithDescription("Users as received from the Identity service, ordered by user name. `search` matches user name, "
                + "email or display name; `withoutRoles=true` lists users waiting for access (e.g. new SSO users).")
            .RequirePermission(AuthorizationPermissions.RolesView, AuthorizationPermissions.UserRolesManage);

        group.MapGet("/{id:guid}", GetUserAccess)
            .WithName("GetUserAccess")
            .WithSummary("Get a user's roles and effective permissions")
            .WithDescription("Effective permissions = the union of the user's roles' permissions (empty for a disabled user), "
                + "each with the roles that grant it. This is what every service enforces.")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequirePermission(AuthorizationPermissions.RolesView, AuthorizationPermissions.UserRolesManage);

        group.MapPost("/{id:guid}/roles", AssignRole)
            .WithIdempotency()
            .WithName("AssignRole")
            .WithSummary("Give a user a role")
            .WithDescription("The user's new permissions reach every service within about a second (no new sign-in). "
                + "Assigning a role the user already has changes nothing.")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequirePermission(AuthorizationPermissions.UserRolesManage);

        group.MapDelete("/{id:guid}/roles/{roleId:guid}", RemoveRole)
            .WithName("RemoveRole")
            .WithSummary("Take a role away from a user")
            .WithDescription("409: the last active Platform Administrator keeps that role.")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesValidationProblem(StatusCodes.Status409Conflict)
            .RequirePermission(AuthorizationPermissions.UserRolesManage);

        return app;
    }

    private static async Task<Ok<PagedResult<UserSummaryDto>>> ListUsers(
        [Description("Text to look for in user name, email or display name.")] string? search,
        [Description("true: only users with no role; false: only users with a role. Default: all.")] bool? withoutRoles,
        [Description("1-based page number. Default 1.")] int? page,
        [Description("Rows per page, 1-100. Default 10.")] int? pageSize,
        ListUsersQueryHandler handler,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await handler.Handle(new ListUsersQuery(search, withoutRoles, page ?? 1, pageSize ?? 10), cancellationToken));

    private static async Task<Results<Ok<UserAccessDto>, ProblemHttpResult>> GetUserAccess(
        [Description("User id (the `sub` of their token).")] Guid id, GetUserAccessQueryHandler handler, CancellationToken cancellationToken) =>
        ToOk(await handler.Handle(new GetUserAccessQuery(id), cancellationToken));

    private static async Task<Results<Ok<UserAccessDto>, ProblemHttpResult>> AssignRole(
        [Description("User id.")] Guid id, AssignRoleRequest request, AssignRoleCommandHandler handler, CancellationToken cancellationToken) =>
        ToOk(await handler.Handle(new AssignRoleCommand(id, request.RoleId), cancellationToken));

    private static async Task<Results<Ok<UserAccessDto>, ProblemHttpResult>> RemoveRole(
        [Description("User id.")] Guid id, [Description("Role id.")] Guid roleId, RemoveRoleCommandHandler handler, CancellationToken cancellationToken) =>
        ToOk(await handler.Handle(new RemoveRoleCommand(id, roleId), cancellationToken));

    private static Results<Ok<T>, ProblemHttpResult> ToOk<T>(BB.Domain.Result<T> result) =>
        result.IsSuccess ? TypedResults.Ok(result.Value) : result.ToProblem();
}

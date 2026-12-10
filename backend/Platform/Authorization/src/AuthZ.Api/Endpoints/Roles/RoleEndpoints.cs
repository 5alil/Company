using System.ComponentModel;
using AuthZ.Api.Permissions;
using AuthZ.Api.Requests;
using AuthZ.Application.Features.Roles;
using AuthZ.Application.Features.Roles.Commands.CreateRole;
using AuthZ.Application.Features.Roles.Commands.DeleteRole;
using AuthZ.Application.Features.Roles.Commands.UpdateRole;
using AuthZ.Application.Features.Roles.Queries.GetRoleById;
using AuthZ.Application.Features.Roles.Queries.ListRoleUsers;
using AuthZ.Application.Features.Roles.Queries.ListRoles;
using AuthZ.Application.Features.UserAccess;
using BB.Web;
using BB.Web.Idempotency;
using Microsoft.AspNetCore.Http.HttpResults;
using Platform.Authorization.Client.Enforcement;

namespace AuthZ.Api.Endpoints.Roles;

/// <summary>Roles admin API (phase 4 admin console). Thin: binds input, calls the handler, maps the result.</summary>
public static class RoleEndpoints
{
    public static IEndpointRouteBuilder MapRoleEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/roles").WithTags("Roles");

        group.MapGet("/", ListRoles)
            .WithName("ListRoles")
            .WithSummary("List roles")
            .WithDescription("System roles first, then by name, with their permission codes and number of users. "
                + "Also readable with `Authorization.UserRoles.Manage`, to pick the roles to assign.")
            .RequirePermission(AuthorizationPermissions.RolesView, AuthorizationPermissions.UserRolesManage);

        group.MapGet("/{id:guid}", GetRoleById)
            .WithName("GetRoleById")
            .WithSummary("Get a role")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequirePermission(AuthorizationPermissions.RolesView);

        group.MapGet("/{id:guid}/users", ListRoleUsers)
            .WithName("ListRoleUsers")
            .WithSummary("List the users who hold a role")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequirePermission(AuthorizationPermissions.RolesView);

        group.MapPost("/", CreateRole)
            .WithIdempotency()
            .WithName("CreateRole")
            .WithSummary("Create a role")
            .WithDescription("Permissions must be codes of the catalog that are not deprecated. "
                + "400: invalid fields (`errors` is keyed by field). 409: the name is already used.")
            .ProducesValidationProblem(StatusCodes.Status400BadRequest)
            .ProducesValidationProblem(StatusCodes.Status409Conflict)
            .RequirePermission(AuthorizationPermissions.RolesManage);

        group.MapPut("/{id:guid}", UpdateRole)
            .WithName("UpdateRole")
            .WithSummary("Change a role's name, description and permissions")
            .WithDescription("Every user holding the role gets the new permissions within about a second (no new sign-in). "
                + "409: the name is already used, or the role is a system role (read-only).")
            .ProducesValidationProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesValidationProblem(StatusCodes.Status409Conflict)
            .RequirePermission(AuthorizationPermissions.RolesManage);

        group.MapDelete("/{id:guid}", DeleteRole)
            .WithName("DeleteRole")
            .WithSummary("Delete a role")
            .WithDescription("Its users lose it at once. 409: a system role cannot be deleted.")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesValidationProblem(StatusCodes.Status409Conflict)
            .RequirePermission(AuthorizationPermissions.RolesManage);

        return app;
    }

    private static async Task<Ok<IReadOnlyList<RoleDto>>> ListRoles(ListRolesQueryHandler handler, CancellationToken cancellationToken) =>
        TypedResults.Ok(await handler.Handle(new ListRolesQuery(), cancellationToken));

    private static async Task<Results<Ok<RoleDto>, ProblemHttpResult>> GetRoleById(
        [Description("Role id.")] Guid id, GetRoleByIdQueryHandler handler, CancellationToken cancellationToken) =>
        ToOk(await handler.Handle(new GetRoleByIdQuery(id), cancellationToken));

    private static async Task<Results<Ok<IReadOnlyList<UserSummaryDto>>, ProblemHttpResult>> ListRoleUsers(
        [Description("Role id.")] Guid id, ListRoleUsersQueryHandler handler, CancellationToken cancellationToken) =>
        ToOk(await handler.Handle(new ListRoleUsersQuery(id), cancellationToken));

    private static async Task<Results<Created<RoleDto>, ProblemHttpResult>> CreateRole(
        RoleRequest request, CreateRoleCommandHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.Handle(new CreateRoleCommand(request.Name, request.Description, request.Permissions), cancellationToken);
        return result.IsSuccess ? TypedResults.Created($"/roles/{result.Value.Id}", result.Value) : result.ToProblem();
    }

    private static async Task<Results<Ok<RoleDto>, ProblemHttpResult>> UpdateRole(
        [Description("Role id.")] Guid id, RoleRequest request, UpdateRoleCommandHandler handler, CancellationToken cancellationToken) =>
        ToOk(await handler.Handle(new UpdateRoleCommand(id, request.Name, request.Description, request.Permissions, request.Version), cancellationToken));

    private static async Task<Results<NoContent, ProblemHttpResult>> DeleteRole(
        [Description("Role id.")] Guid id, DeleteRoleCommandHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.Handle(new DeleteRoleCommand(id), cancellationToken);
        return result.IsSuccess ? TypedResults.NoContent() : result.ToProblem();
    }

    private static Results<Ok<T>, ProblemHttpResult> ToOk<T>(BB.Domain.Result<T> result) =>
        result.IsSuccess ? TypedResults.Ok(result.Value) : result.ToProblem();
}

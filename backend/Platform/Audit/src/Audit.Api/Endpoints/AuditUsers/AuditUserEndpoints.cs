using System.ComponentModel;
using Audit.Api.Permissions;
using Audit.Application.Features.AuditUsers.Queries.ListAuditUsers;
using BB.Web;
using Microsoft.AspNetCore.Http.HttpResults;
using Platform.Authorization.Client.Enforcement;

namespace Audit.Api.Endpoints.AuditUsers;

/// <summary>The user picker of the audit log's "who" filter, from the copy of Identity's users.</summary>
public static class AuditUserEndpoints
{
    public static IEndpointRouteBuilder MapAuditUserEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/users", ListUsers)
            .WithTags("Audit trail")
            .WithName("ListAuditUsers")
            .WithSummary("Find users for the \"who\" filter")
            .WithDescription("Users as received from the Identity service, ordered by user name. `search` matches user name, "
                + "display name or email.")
            .ProducesValidationProblem()
            .RequirePermission(AuditPermissions.RecordsView, AuditPermissions.SecurityEventsView);
        return app;
    }

    private static async Task<Results<Ok<IReadOnlyList<AuditUserDto>>, ProblemHttpResult>> ListUsers(
        [Description("Text to look for in user name, display name or email.")] string? search,
        [Description("Most users returned, 1-50. Default 20.")] int? limit,
        ListAuditUsersQueryHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.Handle(new ListAuditUsersQuery(search, limit ?? ListAuditUsersQueryHandler.DefaultLimit), cancellationToken);
        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.ToProblem();
    }
}

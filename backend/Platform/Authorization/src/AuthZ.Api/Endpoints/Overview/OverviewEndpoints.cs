using AuthZ.Api.Permissions;
using AuthZ.Application.Features.Overview;
using AuthZ.Application.Features.Overview.Queries.GetOverview;
using Microsoft.AspNetCore.Http.HttpResults;
using Platform.Authorization.Client.Enforcement;

namespace AuthZ.Api.Endpoints.Overview;

/// <summary>The admin console's home page (phase 4): counts, users waiting for a role, missing manifests.</summary>
public static class OverviewEndpoints
{
    public static IEndpointRouteBuilder MapOverviewEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/overview", GetOverview)
            .WithTags("Overview")
            .WithName("GetOverview")
            .WithSummary("Numbers for the admin console's home page")
            .WithDescription("Users, roles and services; the first users with no role (they can sign in but may do nothing, "
                + "e.g. new SSO users); every service with its permission counts and last manifest time; and the expected "
                + "services (`AuthZ:Catalog:ExpectedServices`) whose manifest has not arrived.")
            .RequirePermission(AuthorizationPermissions.CatalogView);

        return app;
    }

    private static async Task<Ok<OverviewDto>> GetOverview(GetOverviewQueryHandler handler, CancellationToken cancellationToken) =>
        TypedResults.Ok(await handler.Handle(new GetOverviewQuery(), cancellationToken));
}

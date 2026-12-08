using System.ComponentModel;
using AuthZ.Api.Permissions;
using AuthZ.Application.Features.PermissionCatalog;
using AuthZ.Application.Features.PermissionCatalog.Queries.GetCatalog;
using Microsoft.AspNetCore.Http.HttpResults;
using Platform.Authorization.Client.Enforcement;

namespace AuthZ.Api.Endpoints.Catalog;

/// <summary>Read-only permission catalog: filled by the services' manifests, never edited by hand.</summary>
public static class CatalogEndpoints
{
    public static IEndpointRouteBuilder MapCatalogEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/catalog", GetCatalog)
            .WithTags("Catalog")
            .WithName("GetPermissionCatalog")
            .WithSummary("List every service and its permissions")
            .WithDescription("Services ordered by name, permissions by code, with English and Arabic names. A permission its "
                + "service no longer declares is `isDeprecated` (kept so roles that hold it can be reviewed). "
                + "Also readable with `Authorization.Roles.Manage`, to build roles.")
            .RequirePermission(AuthorizationPermissions.CatalogView, AuthorizationPermissions.RolesManage);

        return app;
    }

    private static async Task<Ok<IReadOnlyList<CatalogServiceDto>>> GetCatalog(
        [Description("Include deprecated permissions. Default true.")] bool? includeDeprecated,
        GetCatalogQueryHandler handler,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await handler.Handle(new GetCatalogQuery(includeDeprecated ?? true), cancellationToken));
}

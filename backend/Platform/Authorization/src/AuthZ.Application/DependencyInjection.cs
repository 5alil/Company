using AuthZ.Application.DomainEventHandlers;
using AuthZ.Application.Features.Overview.Queries.GetOverview;
using AuthZ.Application.Features.PermissionCatalog;
using AuthZ.Application.Features.PermissionCatalog.Queries.GetCatalog;
using AuthZ.Application.Features.Roles.Commands.CreateRole;
using AuthZ.Application.Features.Roles.Commands.DeleteRole;
using AuthZ.Application.Features.Roles.Commands.EnsureSystemRoles;
using AuthZ.Application.Features.Roles.Commands.UpdateRole;
using AuthZ.Application.Features.Roles.Queries.GetRoleById;
using AuthZ.Application.Features.Roles.Queries.ListRoleUsers;
using AuthZ.Application.Features.Roles.Queries.ListRoles;
using AuthZ.Application.Features.UserAccess.Commands.AssignRole;
using AuthZ.Application.Features.UserAccess.Commands.ReconcileSnapshots;
using AuthZ.Application.Features.UserAccess.Commands.RemoveRole;
using AuthZ.Application.Features.UserAccess.Queries.GetUserAccess;
using AuthZ.Application.Features.UserAccess.Queries.ListUsers;
using AuthZ.Application.IntegrationEventHandlers;
using AuthZ.Application.IntegrationEventHandlers.Identity;
using AuthZ.Application.Seeding;
using Microsoft.Extensions.DependencyInjection;

namespace AuthZ.Application;

/// <summary>Registers the Authorization use-case handlers, event handlers, and the seed and catalog settings.</summary>
public static class DependencyInjection
{
    public static IServiceCollection AddAuthZApplication(
        this IServiceCollection services, AuthorizationSeed seed, CatalogSettings? catalogSettings = null)
    {
        services.AddSingleton(seed);
        services.AddSingleton(catalogSettings ?? new CatalogSettings());
        services.AddScoped<PublishEffectivePermissionsSnapshot>();

        services.AddScoped<GetCatalogQueryHandler>();
        services.AddScoped<GetOverviewQueryHandler>();

        services.AddScoped<ListRolesQueryHandler>();
        services.AddScoped<GetRoleByIdQueryHandler>();
        services.AddScoped<ListRoleUsersQueryHandler>();
        services.AddScoped<CreateRoleCommandHandler>();
        services.AddScoped<UpdateRoleCommandHandler>();
        services.AddScoped<DeleteRoleCommandHandler>();
        services.AddScoped<EnsureSystemRolesCommandHandler>();

        services.AddScoped<ListUsersQueryHandler>();
        services.AddScoped<GetUserAccessQueryHandler>();
        services.AddScoped<AssignRoleCommandHandler>();
        services.AddScoped<RemoveRoleCommandHandler>();
        services.AddScoped<ReconcileSnapshotsCommandHandler>();

        services.AddScoped<PermissionsManifestReceivedHandler>();
        services.AddScoped<UserEventsHandler>();
        return services;
    }
}

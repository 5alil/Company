using AuthZ.Application.Features.Roles.Commands.EnsureSystemRoles;

namespace AuthZ.Api.Seeding;

/// <summary>
/// Startup data: the system role "Platform Administrator" (kept in step with code on every start) and the optional seed
/// roles of <c>AuthZ:Seed:Roles</c> (created once). The first administrator gets them when Identity registers them
/// (<c>AuthZ:Seed:AdministratorUserName</c>, see <c>UserEventsHandler</c>).
/// </summary>
public static class AuthZSeeder
{
    public static async Task SeedAuthZAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(AuthZSeeder));
        var result = await scope.ServiceProvider.GetRequiredService<EnsureSystemRolesCommandHandler>()
            .Handle(new EnsureSystemRolesCommand(), cancellationToken);
        if (result.IsFailure)
        {
            throw new InvalidOperationException("AuthZ seed roles are invalid: " + string.Join(" ", result.Errors.Select(e => e.Message)));
        }

        if (result.Value.Count > 0)
        {
            logger.LogInformation("Seeded roles: {Roles}", string.Join(", ", result.Value));
        }
    }
}

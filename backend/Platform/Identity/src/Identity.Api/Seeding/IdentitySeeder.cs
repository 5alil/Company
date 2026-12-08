using Identity.Api.OpenIdConnect;
using Identity.Application.Features.Users.Commands.EnsureAdministrator;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Identity.Api.Seeding;

/// <summary>
/// Startup data: the first administrator (only while there is no user) and the <c>web-bff</c> client, kept in step
/// with configuration on every start.
/// </summary>
public static class IdentitySeeder
{
    public static async Task SeedIdentityAsync(this IServiceProvider services, IdentityServerOptions options, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(IdentitySeeder));

        await EnsureAdministratorAsync(scope.ServiceProvider, options.Seed, logger, cancellationToken);
        await UpsertWebBffClientAsync(scope.ServiceProvider, options.WebBffClient, cancellationToken);
    }

    private static async Task EnsureAdministratorAsync(
        IServiceProvider services, IdentityServerOptions.SeedSettings seed, ILogger logger, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(seed.Password))
        {
            return;
        }

        var handler = services.GetRequiredService<EnsureAdministratorCommandHandler>();
        var result = await handler.Handle(
            new EnsureAdministratorCommand(seed.UserName, seed.Email, seed.DisplayName, seed.Password), cancellationToken);
        if (result.IsFailure)
        {
            throw new InvalidOperationException(
                "Identity:Seed is invalid: " + string.Join(" ", result.Errors.Select(e => e.Message)));
        }

        if (result.Value is not null)
        {
            logger.LogWarning(
                "Created the first administrator '{UserName}'. The password must be changed at the first sign-in.", result.Value.UserName);
        }
    }

    private static async Task UpsertWebBffClientAsync(
        IServiceProvider services, IdentityServerOptions.WebBffClientSettings client, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(client.ClientSecret))
        {
            throw new InvalidOperationException("Identity:WebBffClient:ClientSecret is not configured.");
        }

        var descriptor = new OpenIddictApplicationDescriptor
        {
            ClientId = IdentityServerOptions.WebBffClientSettings.ClientId,
            ClientSecret = client.ClientSecret,
            ClientType = ClientTypes.Confidential,
            ConsentType = ConsentTypes.Implicit,
            DisplayName = "Web BFF",
            Permissions =
            {
                Permissions.Endpoints.Authorization,
                Permissions.Endpoints.Token,
                Permissions.Endpoints.Revocation,
                Permissions.GrantTypes.AuthorizationCode,
                Permissions.GrantTypes.RefreshToken,
                Permissions.ResponseTypes.Code,
                Permissions.Scopes.Profile,
                Permissions.Scopes.Email,
                Permissions.Prefixes.Scope + TokenClaims.ApiScope,
            },
            Requirements = { Requirements.Features.ProofKeyForCodeExchange },
        };
        foreach (var uri in client.RedirectUris)
        {
            descriptor.RedirectUris.Add(new Uri(uri, UriKind.Absolute));
        }

        foreach (var uri in client.PostLogoutRedirectUris)
        {
            descriptor.PostLogoutRedirectUris.Add(new Uri(uri, UriKind.Absolute));
        }

        var applications = services.GetRequiredService<IOpenIddictApplicationManager>();
        var existing = await applications.FindByClientIdAsync(descriptor.ClientId, cancellationToken);
        if (existing is null)
        {
            await applications.CreateAsync(descriptor, cancellationToken);
        }
        else
        {
            await applications.UpdateAsync(existing, descriptor, cancellationToken);
        }
    }
}

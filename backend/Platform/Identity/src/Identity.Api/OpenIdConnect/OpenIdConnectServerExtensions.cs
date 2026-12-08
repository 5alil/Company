using System.Security.Cryptography.X509Certificates;
using OpenIddict.Validation.AspNetCore;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Identity.Api.OpenIdConnect;

/// <summary>
/// The OpenID Connect server (OpenIddict) with the settings proven by the phase 0 spike (docs/AUTH-PLAN.md §13), and
/// token validation for Identity's own admin API.
/// </summary>
public static class OpenIdConnectServerExtensions
{
    /// <summary>Authorization policy of the admin API: a valid access token issued by this server.</summary>
    public const string AdminApiPolicy = "IdentityAdminApi";

    public static IServiceCollection AddIdentityOpenIdConnectServer(
        this IServiceCollection services, IdentityServerOptions options, IHostEnvironment environment)
    {
        if (!Uri.TryCreate(options.Issuer, UriKind.Absolute, out var issuer))
        {
            throw new InvalidOperationException("Identity:Issuer must be an absolute URL, e.g. https://identity.example.com/.");
        }

        services.AddOpenIddict()
            .AddServer(server =>
            {
                server.SetIssuer(issuer);
                server.SetAuthorizationEndpointUris("connect/authorize")
                    .SetTokenEndpointUris("connect/token")
                    .SetRevocationEndpointUris("connect/revoke");

                server.AllowAuthorizationCodeFlow().RequireProofKeyForCodeExchange();
                server.Configure(o => o.CodeChallengeMethods.Remove(CodeChallengeMethods.Plain)); // S256 only
                server.AllowRefreshTokenFlow();

                server.SetAccessTokenLifetime(options.Tokens.AccessTokenLifetime);
                // Rolling: each refresh issues a new token. The absolute limit is checked by the token endpoint.
                server.SetRefreshTokenLifetime(options.Tokens.RefreshTokenIdleLifetime);
                // A refresh token works once: replaying an old one revokes the whole session (spike finding 3).
                server.SetRefreshTokenReuseLeeway(TimeSpan.Zero);
                // Opaque refresh tokens; the payload stays in OIDC_TOKENS (spike finding 4).
                server.UseReferenceRefreshTokens();
                // Services read the access token as a plain signed JWT.
                server.DisableAccessTokenEncryption();

                server.RegisterScopes(Scopes.Profile, Scopes.Email, Scopes.OfflineAccess, TokenClaims.ApiScope);

                // Revoking a refresh token (sign-out) ends its whole session.
                server.AddEventHandler(EndSessionOnRevocation.Descriptor);

                AddKeys(server, options.Keys, environment);

                var aspNetCore = server.UseAspNetCore()
                    .EnableAuthorizationEndpointPassthrough()
                    .EnableTokenEndpointPassthrough();
                if (!options.RequireHttps)
                {
                    aspNetCore.DisableTransportSecurityRequirement();
                }
            })
            .AddValidation(validation =>
            {
                validation.UseLocalServer();
                validation.AddAudiences(TokenClaims.ApiResource);
                // A revoked session stops working on the admin API at once, not only when its access token expires.
                validation.EnableAuthorizationEntryValidation();
                validation.UseAspNetCore();
            });

        services.AddAuthorizationBuilder()
            .AddPolicy(AdminApiPolicy, policy => policy
                .AddAuthenticationSchemes(OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme)
                .RequireAuthenticatedUser());

        return services;
    }

    private static void AddKeys(OpenIddictServerBuilder server, IdentityServerOptions.KeySettings keys, IHostEnvironment environment)
    {
        if (!string.IsNullOrWhiteSpace(keys.SigningCertificatePath))
        {
            server.AddSigningCertificate(X509CertificateLoader.LoadPkcs12FromFile(
                keys.SigningCertificatePath, keys.SigningCertificatePassword, X509KeyStorageFlags.EphemeralKeySet));
        }
        else if (environment.IsDevelopment())
        {
            // Self-signed, kept in the current user's certificate store, so tokens survive restarts.
            server.AddDevelopmentSigningCertificate();
        }
        else
        {
            throw new InvalidOperationException("Identity:Keys:SigningCertificatePath is required outside development.");
        }

        if (!string.IsNullOrWhiteSpace(keys.EncryptionCertificatePath))
        {
            server.AddEncryptionCertificate(X509CertificateLoader.LoadPkcs12FromFile(
                keys.EncryptionCertificatePath, keys.EncryptionCertificatePassword, X509KeyStorageFlags.EphemeralKeySet));
        }
        else if (environment.IsDevelopment())
        {
            server.AddDevelopmentEncryptionCertificate();
        }
        else
        {
            throw new InvalidOperationException("Identity:Keys:EncryptionCertificatePath is required outside development.");
        }
    }
}

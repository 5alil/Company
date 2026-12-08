using System.Security.Claims;
using Identity.Application.Features.Users;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Identity.Api.OpenIdConnect;

/// <summary>Builds the claims of our tokens (docs/AUTH-PLAN.md §5) from the user's current profile. No permissions here, on purpose.</summary>
public static class TokenClaims
{
    /// <summary>Audience (<c>aud</c>) of access tokens: what every service checks.</summary>
    public const string ApiResource = "company-api";

    /// <summary>Scope that gives access to <see cref="ApiResource"/>.</summary>
    public const string ApiScope = "company-api";

    public const string SessionId = "sid";

    public static ClaimsIdentity Create(UserDto user, string sessionId, string authenticationMethod, string identityProvider)
    {
        var identity = new ClaimsIdentity(
            authenticationType: OpenIddict.Server.AspNetCore.OpenIddictServerAspNetCoreDefaults.AuthenticationScheme,
            nameType: Claims.Name,
            roleType: Claims.Role);

        identity.SetClaim(Claims.Subject, user.Id.ToString())
            .SetClaim(Claims.Name, user.DisplayName)
            .SetClaim(Claims.Email, user.Email)
            .SetClaim(Claims.PreferredUsername, user.UserName)
            .SetClaim(SessionId, sessionId)
            .SetClaim(SessionCookie.AuthenticationMethodClaim, authenticationMethod)
            .SetClaim(SessionCookie.IdentityProviderClaim, identityProvider);

        identity.SetResources(ApiResource);
        // Every claim above goes to the access token (read by services) and the identity token (read by Web.Bff).
        identity.SetDestinations(_ => [Destinations.AccessToken, Destinations.IdentityToken]);
        return identity;
    }
}

using Identity.Application.Abstractions;
using Identity.Domain.Users;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using static OpenIddict.Server.OpenIddictServerEvents;
using static OpenIddict.Server.OpenIddictServerHandlers.Revocation;

namespace Identity.Api.OpenIdConnect;

/// <summary>
/// Sign-out: when a client revokes a refresh token (Web.Bff's <c>/bff/auth/logout</c>), the whole session it belongs to
/// (the OpenIddict authorization, <c>sid</c>) is revoked too, with every token issued in it. OpenIddict alone would
/// revoke only that one token and leave the session listed as valid.
/// </summary>
internal sealed class EndSessionOnRevocation(ISessionStore sessions, ILogger<EndSessionOnRevocation> logger)
    : IOpenIddictServerHandler<HandleRevocationRequestContext>
{
    public static OpenIddictServerHandlerDescriptor Descriptor { get; } =
        OpenIddictServerHandlerDescriptor.CreateBuilder<HandleRevocationRequestContext>()
            .UseScopedHandler<EndSessionOnRevocation>()
            .SetOrder(RevokeToken.Descriptor.Order + 1_000)
            .SetType(OpenIddictServerHandlerType.Custom)
            .Build();

    public async ValueTask HandleAsync(HandleRevocationRequestContext context)
    {
        var principal = context.GenericTokenPrincipal;
        if (principal is null || !principal.HasTokenType(OpenIddictConstants.TokenTypeIdentifiers.RefreshToken))
        {
            return;
        }

        var sessionId = principal.GetAuthorizationId();
        if (sessionId is null || !Guid.TryParse(principal.GetClaim(OpenIddictConstants.Claims.Subject), out var userId))
        {
            return;
        }

        if (await sessions.RevokeAsync(new UserId(userId), sessionId, context.CancellationToken))
        {
            logger.LogInformation("Session {SessionId} of user {UserId} ended by sign-out", sessionId, userId);
        }
    }
}

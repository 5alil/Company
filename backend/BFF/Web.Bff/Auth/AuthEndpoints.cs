using System.Security.Cryptography;
using System.Text;
using BB.Application.Security;
using BB.Security;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using Platform.Authorization.Client.Enforcement;
using Web.Bff.RateLimiting;

namespace Web.Bff.Auth;

/// <summary>
/// <c>/bff/auth/*</c>: the frontend's sign-in contract (docs/AUTH-PLAN.md §6.1, §6.4; <c>frontend/src/app/auth/authApi.ts</c>).
/// Web.Bff is the confidential client <c>web-bff</c> of Identity: authorization code + PKCE (S256), the refresh token
/// kept in an HttpOnly cookie, the access token handed to the SPA.
/// </summary>
public static class AuthEndpoints
{
    private const int MaxStateLength = 1024;

    public static IEndpointRouteBuilder MapBffAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(AuthCookies.Path);

        group.MapGet("/login", Login).AllowAnonymous().RequireRateLimiting(AuthRateLimiting.SignInFlowPolicy);
        group.MapPost("/token", ExchangeCode).AllowAnonymous().RequireRateLimiting(AuthRateLimiting.SignInFlowPolicy);
        group.MapPost("/refresh", Refresh).AllowAnonymous().RequireRateLimiting(AuthRateLimiting.RefreshPolicy);
        group.MapPost("/logout", Logout).AllowAnonymous();
        group.MapGet("/me", Me).RequireAuthorization();

        return app;
    }

    /// <summary>
    /// Starts a sign-in: new PKCE verifier and state in the sign-in cookie, then the browser goes to Identity's
    /// authorization endpoint (through the gateway). Identity shows the login page when there is no sign-in yet.
    /// </summary>
    private static Results<RedirectHttpResult, ProblemHttpResult> Login(
        string? returnUrl, string? state, HttpContext http, AuthCookies cookies, IOptions<BffAuthOptions> options)
    {
        var settings = options.Value;
        var redirectUri = string.IsNullOrEmpty(returnUrl) ? settings.RedirectUris.FirstOrDefault() : returnUrl;
        if (redirectUri is null || !settings.RedirectUris.Contains(redirectUri, StringComparer.Ordinal))
        {
            return BadRequest("Unknown returnUrl", "returnUrl must be one of the registered callback URLs.");
        }

        if (state is { Length: > MaxStateLength })
        {
            return BadRequest("State too long", $"state can be at most {MaxStateLength} characters.");
        }

        // 256 random bits each (RFC 7636 §4.1). The app's own state (the page to come back to) is kept as given.
        var codeVerifier = Base64UrlTextEncoder.Encode(RandomNumberGenerator.GetBytes(32));
        state = string.IsNullOrEmpty(state) ? Base64UrlTextEncoder.Encode(RandomNumberGenerator.GetBytes(16)) : state;
        cookies.SetAuthorizationRequest(http.Response, new AuthorizationRequest(codeVerifier, state, redirectUri));

        var authorizeUrl = QueryHelpers.AddQueryString(settings.BrowserAuthorizationEndpoint, new Dictionary<string, string?>
        {
            ["client_id"] = settings.ClientId,
            ["response_type"] = "code",
            ["redirect_uri"] = redirectUri,
            ["scope"] = settings.Scope,
            ["state"] = state,
            ["code_challenge"] = Base64UrlTextEncoder.Encode(SHA256.HashData(Encoding.ASCII.GetBytes(codeVerifier))),
            ["code_challenge_method"] = "S256",
        });
        return TypedResults.Redirect(authorizeUrl);
    }

    /// <summary>
    /// The callback's code → tokens. Only for the browser that started the sign-in (its cookie holds the verifier), with
    /// the same <c>state</c>, and only for a response issued by our Identity (<c>iss</c>, RFC 9207).
    /// </summary>
    private static async Task<Results<Ok<AccessTokenResponse>, ProblemHttpResult>> ExchangeCode(
        TokenRequest request,
        HttpContext http,
        AuthCookies cookies,
        IdentityTokenClient identity,
        IOptions<PlatformAuthenticationOptions> authentication,
        CancellationToken cancellationToken)
    {
        var started = cookies.TakeAuthorizationRequest(http);
        if (started is null)
        {
            return BadRequest("No sign-in in progress", "The sign-in expired or was started in another browser. Start again.");
        }

        if (string.IsNullOrEmpty(request.Code) || !string.Equals(request.State, started.State, StringComparison.Ordinal))
        {
            return BadRequest("Invalid callback", "The callback does not match the sign-in that was started.");
        }

        if (!SameIssuer(request.Iss, authentication.Value.Authority))
        {
            return BadRequest("Invalid callback", "The authorization response was not issued by our Identity service.");
        }

        var result = await identity.ExchangeCodeAsync(request.Code, started.CodeVerifier, started.RedirectUri, cancellationToken);
        if (!result.Succeeded)
        {
            return result.Error == IdentityTokenClient.Unavailable
                ? Unavailable()
                : BadRequest("Sign-in failed", "The authorization code was refused. Start again.");
        }

        return Issue(http, cookies, result);
    }

    /// <summary>New access token from the refresh cookie (rotated on every use). 401 when the session is over.</summary>
    private static async Task<Results<Ok<AccessTokenResponse>, ProblemHttpResult>> Refresh(
        HttpContext http, AuthCookies cookies, RefreshCoordinator coordinator, CancellationToken cancellationToken)
    {
        var refreshToken = cookies.GetRefreshToken(http.Request);
        if (refreshToken is null)
        {
            return SessionEnded();
        }

        var result = await coordinator.RefreshAsync(refreshToken, cancellationToken);
        if (result.Succeeded)
        {
            return Issue(http, cookies, result);
        }

        if (result.Error == IdentityTokenClient.Unavailable)
        {
            return Unavailable();
        }

        cookies.DeleteRefreshToken(http.Response);
        return SessionEnded();
    }

    /// <summary>Sign-out: Identity revokes the refresh token and ends its session; the cookie is removed. Always 204.</summary>
    private static async Task<NoContent> Logout(
        HttpContext http, AuthCookies cookies, IdentityTokenClient identity, RefreshCoordinator coordinator, CancellationToken cancellationToken)
    {
        var refreshToken = cookies.GetRefreshToken(http.Request);
        if (refreshToken is not null)
        {
            coordinator.Forget(refreshToken);
            await identity.RevokeAsync(refreshToken, cancellationToken);
        }

        cookies.DeleteRefreshToken(http.Response);
        cookies.TakeAuthorizationRequest(http);
        return TypedResults.NoContent();
    }

    /// <summary>
    /// The signed-in user, from the access token, with their effective permissions from this gateway's own copy of the
    /// Authorization snapshots (docs/AUTH-PLAN.md §7): never from the token. 503 until that copy has been read.
    /// </summary>
    private static Results<Ok<CurrentUserResponse>, ProblemHttpResult> Me(ICurrentUser user, IPermissionChecker permissions, HttpContext http)
    {
        if (!permissions.IsReady)
        {
            return TypedResults.Problem(
                title: "Permissions loading", detail: "Try again shortly.", statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        http.Response.Headers.CacheControl = "no-store";
        return TypedResults.Ok(new CurrentUserResponse(
            user.RequiredUserId.ToString(),
            user.Name ?? user.UserName ?? string.Empty,
            user.Email ?? string.Empty,
            [.. permissions.GetPermissions(http.User).Order(StringComparer.Ordinal)]));
    }

    private static Ok<AccessTokenResponse> Issue(HttpContext http, AuthCookies cookies, TokenResult result)
    {
        if (!string.IsNullOrEmpty(result.RefreshToken))
        {
            cookies.SetRefreshToken(http.Response, result.RefreshToken);
        }

        http.Response.Headers.CacheControl = "no-store";
        return TypedResults.Ok(new AccessTokenResponse(result.AccessToken!, result.ExpiresIn));
    }

    private static bool SameIssuer(string? iss, string authority) =>
        Uri.TryCreate(iss, UriKind.Absolute, out var received)
        && Uri.TryCreate(authority, UriKind.Absolute, out var expected)
        && string.Equals(received.AbsoluteUri.TrimEnd('/'), expected.AbsoluteUri.TrimEnd('/'), StringComparison.Ordinal);

    private static ProblemHttpResult BadRequest(string title, string detail) =>
        TypedResults.Problem(title: title, detail: detail, statusCode: StatusCodes.Status400BadRequest);

    private static ProblemHttpResult SessionEnded() =>
        TypedResults.Problem(title: "Session ended", detail: "Sign in again.", statusCode: StatusCodes.Status401Unauthorized);

    private static ProblemHttpResult Unavailable() =>
        TypedResults.Problem(title: "Identity unavailable", detail: "Try again shortly.", statusCode: StatusCodes.Status503ServiceUnavailable);
}

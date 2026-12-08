using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;

namespace Web.Bff.Auth;

/// <summary>A sign-in started by <c>/bff/auth/login</c>, kept until the code comes back.</summary>
/// <param name="CodeVerifier">PKCE verifier (RFC 7636); only its S256 hash left the BFF.</param>
/// <param name="State">The <c>state</c> sent to Identity; the callback must bring the same one back.</param>
/// <param name="RedirectUri">The redirect URI of the authorization request, needed again for the code exchange.</param>
public sealed record AuthorizationRequest(string CodeVerifier, string State, string RedirectUri);

/// <summary>
/// The BFF's two cookies. Both are HttpOnly, <c>SameSite=Strict</c>, scoped to <c>/bff/auth</c> (never sent to
/// <c>/api</c>) and encrypted with ASP.NET Core Data Protection, so the browser can neither read nor forge them:
/// <list type="bullet">
/// <item><c>company.signin</c>: the PKCE verifier and state of a sign-in in progress (10 minutes, used once).</item>
/// <item><c>company.refresh</c>: the refresh token (decision D9; the access token goes to the SPA in the body).</item>
/// </list>
/// </summary>
public sealed class AuthCookies(IDataProtectionProvider dataProtection, IOptions<BffAuthOptions> options, TimeProvider time)
{
    public const string Path = "/bff/auth";
    private const string SignInCookie = "company.signin";
    private const string RefreshCookie = "company.refresh";

    private readonly ITimeLimitedDataProtector signInProtector =
        dataProtection.CreateProtector("Web.Bff.Auth.SignIn").ToTimeLimitedDataProtector();

    private readonly IDataProtector refreshProtector = dataProtection.CreateProtector("Web.Bff.Auth.Refresh");

    public void SetAuthorizationRequest(HttpResponse response, AuthorizationRequest request)
    {
        var lifetime = options.Value.AuthorizationRequestLifetime;
        var value = signInProtector.Protect(JsonSerializer.Serialize(request), time.GetUtcNow().Add(lifetime));
        response.Cookies.Append(SignInCookie, value, CookieOptions(lifetime));
    }

    /// <summary>Reads and removes the sign-in in progress. Null when there is none, or it expired or was tampered with.</summary>
    public AuthorizationRequest? TakeAuthorizationRequest(HttpContext http)
    {
        if (!http.Request.Cookies.TryGetValue(SignInCookie, out var value) || string.IsNullOrEmpty(value))
        {
            return null;
        }

        http.Response.Cookies.Delete(SignInCookie, CookieOptions(lifetime: null));
        try
        {
            return JsonSerializer.Deserialize<AuthorizationRequest>(signInProtector.Unprotect(value));
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException)
        {
            return null;
        }
    }

    public void SetRefreshToken(HttpResponse response, string refreshToken) =>
        response.Cookies.Append(RefreshCookie, refreshProtector.Protect(refreshToken), CookieOptions(options.Value.RefreshCookieLifetime));

    public string? GetRefreshToken(HttpRequest request)
    {
        if (!request.Cookies.TryGetValue(RefreshCookie, out var value) || string.IsNullOrEmpty(value))
        {
            return null;
        }

        try
        {
            return refreshProtector.Unprotect(value);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    public void DeleteRefreshToken(HttpResponse response) => response.Cookies.Delete(RefreshCookie, CookieOptions(lifetime: null));

    private CookieOptions CookieOptions(TimeSpan? lifetime) => new()
    {
        Path = Path,
        HttpOnly = true,
        Secure = options.Value.SecureCookies,
        SameSite = SameSiteMode.Strict,
        IsEssential = true,
        MaxAge = lifetime,
    };
}

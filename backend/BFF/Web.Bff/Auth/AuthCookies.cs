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
    public const string SignInCookieName = "company.signin";
    private const string SignInCookie = SignInCookieName;
    private const string RefreshCookieName = "company.refresh";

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
        response.Cookies.Append(RefreshCookieName, refreshProtector.Protect(refreshToken), CookieOptions(options.Value.RefreshCookieLifetime));

    /// <summary>
    /// The refresh token of the request's cookie. <see cref="RefreshCookie.Missing"/> when there is none or it was not
    /// issued by Web.Bff (tampered, or protected with a key that no longer exists); <see cref="RefreshCookie.KeysUnavailable"/>
    /// when the key ring could not be read (Coordination Redis down before this pod loaded it): the cookie may be fine,
    /// so the caller answers 503 and keeps it.
    /// </summary>
    public RefreshCookie ReadRefreshToken(HttpRequest request)
    {
        if (!request.Cookies.TryGetValue(RefreshCookieName, out var value) || string.IsNullOrEmpty(value))
        {
            return RefreshCookie.Missing;
        }

        try
        {
            return new RefreshCookie(refreshProtector.Unprotect(value), KeysUnavailable: false);
        }
        catch (Exception ex) when (IsKeyRingUnavailable(ex))
        {
            return RefreshCookie.KeysUnavailableResult;
        }
        catch (CryptographicException)
        {
            return RefreshCookie.Missing;
        }
    }

    public void DeleteRefreshToken(HttpResponse response) => response.Cookies.Delete(RefreshCookieName, CookieOptions(lifetime: null));

    /// <summary>
    /// The key ring could not be read from Redis. Data Protection may wrap the repository's failure in a
    /// <see cref="CryptographicException"/>; the cause is then in the inner exceptions.
    /// </summary>
    internal static bool IsKeyRingUnavailable(Exception exception)
    {
        for (Exception? inner = exception; inner is not null; inner = inner.InnerException)
        {
            if (inner is StackExchange.Redis.RedisException or TimeoutException)
            {
                return true;
            }
        }

        return false;
    }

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

/// <summary>What the refresh cookie of a request holds.</summary>
/// <param name="Token">The refresh token; null when there is no usable cookie.</param>
/// <param name="KeysUnavailable">The key ring could not be read: try again later (503), keep the cookie.</param>
public sealed record RefreshCookie(string? Token, bool KeysUnavailable)
{
    public static readonly RefreshCookie Missing = new(null, false);

    public static readonly RefreshCookie KeysUnavailableResult = new(null, true);
}

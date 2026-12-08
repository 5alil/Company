using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace Identity.Api.OpenIdConnect;

/// <summary>
/// Short-lived cookie that carries a proven sign-in from the login form (or, later, the SSO callback) to the
/// authorization endpoint. It is used once: the authorization endpoint removes it when it issues the code, so every new
/// session needs a new sign-in and signing out of the app cannot be undone by this cookie.
/// </summary>
public static class SessionCookie
{
    public const string Scheme = "Identity.Session";

    public const string AuthenticationMethodClaim = "amr";
    public const string IdentityProviderClaim = "idp";
    public const string LocalProvider = "local";

    public static IServiceCollection AddSessionCookie(this IServiceCollection services, bool requireHttps)
    {
        services.AddAuthentication()
            .AddCookie(Scheme, options =>
            {
                options.Cookie.Name = "company.identity";
                options.Cookie.HttpOnly = true;
                // Lax: the cookie must reach the authorization endpoint on the top-level redirect from the client.
                options.Cookie.SameSite = SameSiteMode.Lax;
                options.Cookie.SecurePolicy = requireHttps ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
                options.ExpireTimeSpan = TimeSpan.FromMinutes(10);
                options.SlidingExpiration = false;

                // An API, not pages: answer 401/403 instead of redirecting.
                options.Events.OnRedirectToLogin = context =>
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return Task.CompletedTask;
                };
                options.Events.OnRedirectToAccessDenied = context =>
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return Task.CompletedTask;
                };
            });
        return services;
    }

    /// <summary>Starts the one-shot sign-in for <paramref name="userId"/> proven with method <paramref name="method"/>.</summary>
    public static Task SignInAsync(HttpContext http, Guid userId, string method, string identityProvider)
    {
        var identity = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                new Claim(AuthenticationMethodClaim, method),
                new Claim(IdentityProviderClaim, identityProvider),
            ],
            Scheme);
        return http.SignInAsync(Scheme, new ClaimsPrincipal(identity));
    }
}

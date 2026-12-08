using BB.Application.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BB.Security;

/// <summary>
/// Trust in our own access tokens, the same way in every service and in Web.Bff (docs/AUTH-PLAN.md §4, §6.3):
/// <list type="bullet">
/// <item>JWT bearer validation against the Identity service (Authority = its issuer): signature through its JWKS, read
/// once and cached (no call per request), issuer, audience <c>company-api</c>, lifetime, token type <c>at+jwt</c>.</item>
/// <item>Fail closed: every endpoint needs a valid token unless it opts out with <c>AllowAnonymous()</c> (health,
/// OpenAPI document). No token or a bad token → <c>401</c>.</item>
/// <item><see cref="ICurrentUser"/> for use cases.</item>
/// </list>
/// Permission checks are added on top of this by <c>Platform.Authorization.Client</c> (phase 3).
/// </summary>
public static class PlatformAuthenticationExtensions
{
    public static IServiceCollection AddPlatformAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(PlatformAuthenticationOptions.SectionName);
        var options = section.Get<PlatformAuthenticationOptions>() ?? new PlatformAuthenticationOptions();
        services.Configure<PlatformAuthenticationOptions>(section);
        if (!Uri.TryCreate(options.Authority, UriKind.Absolute, out _))
        {
            throw new InvalidOperationException(
                $"{PlatformAuthenticationOptions.SectionName}:Authority must be the Identity issuer URL, e.g. http://localhost:5061/.");
        }

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(jwt =>
            {
                jwt.Authority = options.Authority;
                jwt.Audience = options.Audience;
                jwt.RequireHttpsMetadata = options.RequireHttpsMetadata;
                // Keep the JWT claim names (sub, name, sid, ...) as they are.
                jwt.MapInboundClaims = false;
                jwt.TokenValidationParameters.NameClaimType = TokenClaimTypes.Name;
                jwt.TokenValidationParameters.ClockSkew = options.ClockSkew;
                // Only access tokens: an ID token (typ JWT, aud = client) is not accepted as an API credential.
                jwt.TokenValidationParameters.ValidTypes = ["at+jwt"];
            });

        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder(JwtBearerDefaults.AuthenticationScheme)
                .RequireAuthenticatedUser()
                .Build());

        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, HttpCurrentUser>();
        return services;
    }

    /// <summary>
    /// Adds authentication and authorization to the pipeline. Call it after middleware that must stay public (Swagger UI)
    /// and before the endpoints.
    /// </summary>
    public static WebApplication UsePlatformAuthentication(this WebApplication app)
    {
        app.UseAuthentication();
        app.UseAuthorization();
        return app;
    }
}

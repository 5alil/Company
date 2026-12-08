using System.Globalization;
using System.Threading.RateLimiting;
using BB.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Web.Bff.RateLimiting;

/// <summary>
/// Rate limits of Web.Bff's own endpoints, fixed windows: the sign-in surface (docs/AUTH-PLAN.md §12) per client IP
/// address, browser error reports (docs/LOGGING-PLAN.md §10, B6) per signed-in user. Over the limit → <c>429</c>
/// problem details with <c>Retry-After</c>. Identity's lockout still protects each account on its own.
/// Limits come from the "RateLimiting" configuration section. <c>UseRateLimiter()</c> runs after authentication, so the
/// per-user policy sees the user.
/// </summary>
public static class AuthRateLimiting
{
    /// <summary>Password posts (<c>/identity/account/*</c>, gateway route).</summary>
    public const string SignInPolicy = "sign-in";

    /// <summary>Starting a sign-in and exchanging the code (<c>/bff/auth/login</c>, <c>/bff/auth/token</c>).</summary>
    public const string SignInFlowPolicy = "sign-in-flow";

    /// <summary><c>/bff/auth/refresh</c>.</summary>
    public const string RefreshPolicy = "refresh";

    /// <summary><c>/bff/client-errors</c>: 30 reports a minute per user (the token's <c>sub</c>).</summary>
    public const string ClientErrorsPolicy = "client-errors";

    public static IServiceCollection AddAuthRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection("RateLimiting");
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            AddPerIpPolicy(options, SignInPolicy, section.GetSection("SignIn").Get<Limit>() ?? new Limit(10, TimeSpan.FromMinutes(1)));
            AddPerIpPolicy(options, SignInFlowPolicy, section.GetSection("SignInFlow").Get<Limit>() ?? new Limit(30, TimeSpan.FromMinutes(1)));
            AddPerIpPolicy(options, RefreshPolicy, section.GetSection("Refresh").Get<Limit>() ?? new Limit(30, TimeSpan.FromMinutes(1)));
            AddPerUserPolicy(options, ClientErrorsPolicy, section.GetSection("ClientErrors").Get<Limit>() ?? new Limit(30, TimeSpan.FromMinutes(1)));

            options.OnRejected = async (context, cancellationToken) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    context.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
                }

                await context.HttpContext.Response.WriteAsJsonAsync(
                    new ProblemDetails
                    {
                        Status = StatusCodes.Status429TooManyRequests,
                        Title = "Too many attempts",
                        Detail = "Wait a moment and try again.",
                    },
                    options: null,
                    contentType: "application/problem+json",
                    cancellationToken);
            };
        });
        return services;
    }

    private static void AddPerIpPolicy(RateLimiterOptions options, string name, Limit limit) =>
        options.AddPolicy(name, http => RateLimitPartition.GetFixedWindowLimiter(
            http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = limit.PermitLimit, Window = limit.Window, QueueLimit = 0 }));

    /// <summary>
    /// Partitioned by the signed-in user. The endpoints using it require authorization, so an anonymous request is refused
    /// before it is counted; the client IP is only a fallback.
    /// </summary>
    private static void AddPerUserPolicy(RateLimiterOptions options, string name, Limit limit) =>
        options.AddPolicy(name, http => RateLimitPartition.GetFixedWindowLimiter(
            http.User.FindFirst(TokenClaimTypes.Subject)?.Value is { Length: > 0 } subject
                ? "user:" + subject
                : "ip:" + (http.Connection.RemoteIpAddress?.ToString() ?? "unknown"),
            _ => new FixedWindowRateLimiterOptions { PermitLimit = limit.PermitLimit, Window = limit.Window, QueueLimit = 0 }));

    /// <summary><paramref name="PermitLimit"/> requests per <paramref name="Window"/> and partition (client IP or user).</summary>
    private sealed record Limit(int PermitLimit, TimeSpan Window);
}

using BB.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.OpenApi;

namespace BB.Web;

/// <summary>
/// API documentation, the same way in every service:
/// <list type="bullet">
/// <item>OpenAPI document at <c>/openapi/v1.json</c> (also what the frontend's orval generator reads).</item>
/// <item>Swagger UI at <c>/swagger</c> (Development only), on the service and through the gateway
/// (<c>/api/&lt;service&gt;/swagger</c>).</item>
/// <item>Forwarded headers from Web.Bff, so the document's server URL is the gateway's and "Try it out" goes through it.</item>
/// </list>
/// </summary>
public static class ApiDocumentationExtensions
{
    public static IServiceCollection AddServiceApiDocs(this IServiceCollection services, string title, string description)
    {
        services.AddOpenApi(options => options.AddDocumentTransformer((document, _, _) =>
        {
            document.Info ??= new OpenApiInfo();
            document.Info.Title = title;
            document.Info.Description = description;
            document.Info.Version = "v1";
            return Task.CompletedTask;
        }));

        // Web.Bff sends X-Forwarded-Host/Proto/Prefix (e.g. Prefix = /api/sales). Applying them makes PathBase, links and
        // the OpenAPI server URL match what the browser called (Identity also builds its sign-in redirects from them).
        // Loopback is trusted by default; in containers / Kubernetes the gateway's network comes from the
        // "ForwardedHeaders" section (KnownNetworks / KnownProxies, BB.Security.TrustedProxyOptions).
        services.Configure<ForwardedHeadersOptions>(options =>
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
                | ForwardedHeaders.XForwardedHost | ForwardedHeaders.XForwardedPrefix);
        services.AddTrustedProxies();

        return services;
    }

    /// <summary>Call first in the pipeline: everything after it sees the gateway's scheme, host and path base.</summary>
    public static WebApplication UseGatewayForwardedHeaders(this WebApplication app)
    {
        app.UseForwardedHeaders();
        return app;
    }

    public static WebApplication MapServiceApiDocs(this WebApplication app, string title)
    {
        // Public, like /health: the gateway's Swagger page and the frontend generator read it without a token.
        app.MapOpenApi().AllowAnonymous();

        if (app.Environment.IsDevelopment())
        {
            app.UseSwaggerUI(options =>
            {
                // Relative to /swagger/index.html, so it resolves both on the service (/openapi/v1.json)
                // and through the gateway (/api/<service>/openapi/v1.json).
                options.SwaggerEndpoint("../openapi/v1.json", title);
                options.RoutePrefix = "swagger";
                options.DocumentTitle = $"{title} API";
                options.DisplayRequestDuration();
            });
        }

        return app;
    }
}

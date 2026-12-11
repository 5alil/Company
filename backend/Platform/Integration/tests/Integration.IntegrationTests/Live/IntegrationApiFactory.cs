using System.Security.Claims;
using System.Text.Encodings.Web;
using BB.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Platform.Authorization.Client.Enforcement;

namespace Integration.IntegrationTests.Live;

/// <summary>A <see cref="FactAttribute"/> that runs only when <c>COMPANY_INTEGRATION_LIVE_TESTS=1</c> (Oracle INTEGRATION, Redis and Kafka of the local stack up).</summary>
public sealed class IntegrationLiveFactAttribute : FactAttribute
{
    public const string Variable = "COMPANY_INTEGRATION_LIVE_TESTS";

    public IntegrationLiveFactAttribute()
    {
        if (Environment.GetEnvironmentVariable(Variable) != "1")
        {
            Skip = $"Set {Variable}=1 with the local stack up (Oracle user INTEGRATION, Redis, Kafka) to run the live Integration API tests.";
        }
    }
}

/// <summary>
/// One Integration.Api instance as in Development (real Oracle INTEGRATION schema, Redis, Kafka; migrates and seeds on
/// start), with two test seams only: the access token is replaced by a fixed test user, and the permission cache by
/// "has every permission" (no token can be fetched in tests). The mockpartner connector's HTTP calls go to the real
/// MockPartner app given as <paramref name="partner"/> (in memory). Two instances share Oracle and Redis but nothing else,
/// like two pods.
/// </summary>
public sealed class IntegrationApiFactory(Func<HttpMessageHandler> partner) : WebApplicationFactory<Program>
{
    public static readonly Guid UserId = Guid.Parse("7f1d3c52-0d8e-4b8e-9a51-2f8c0e6a9b11");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        // A port nobody listens on for the gRPC host filter (no gRPC service is mapped in I2).
        builder.UseSetting("Grpc:Port", "5194");
        builder.ConfigureTestServices(services =>
        {
            services.PostConfigure<AuthenticationOptions>(options =>
            {
                foreach (var scheme in options.Schemes.Where(s => s.Name == JwtBearerDefaults.AuthenticationScheme))
                {
                    scheme.HandlerType = typeof(TestUserHandler);
                }
            });
            services.RemoveAll<IPermissionChecker>();
            services.AddSingleton<IPermissionChecker, EveryPermission>();
            services.AddHttpClient("connector:mockpartner").ConfigurePrimaryHttpMessageHandler(partner);
        });
    }

    private sealed class TestUserHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var identity = new ClaimsIdentity(
                [new Claim(TokenClaimTypes.Subject, UserId.ToString()), new Claim(TokenClaimTypes.Name, "Integration test")],
                Scheme.Name, TokenClaimTypes.Name, "role");
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }

    private sealed class EveryPermission : IPermissionChecker
    {
        public bool IsReady => true;

        public bool HasAny(ClaimsPrincipal user, IEnumerable<string> permissions) => user.Identity?.IsAuthenticated == true;

        public IReadOnlySet<string> GetPermissions(ClaimsPrincipal user) => new HashSet<string>(
            ["Integration.Connections.View", "Integration.Connections.Manage", "Integration.Secrets.Manage", "Integration.Payloads.View", "Integration.Messages.Replay"],
            StringComparer.Ordinal);
    }
}

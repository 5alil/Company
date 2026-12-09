using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using BB.Observability;
using BB.Observability.Tests.Support;
using BB.Redis;
using BB.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Platform.Authorization.Client.Enforcement;
using StackExchange.Redis;
using Testcontainers.Redis;
using Web.Bff.Auth;
using Web.Bff.RateLimiting;

namespace Web.Bff.Tests.Support;

/// <summary>A throw-away Valkey (the development image) shared by the tests of one collection. Needs Docker.</summary>
public sealed class RedisContainerFixture : IAsyncLifetime
{
    public const string Image = "valkey/valkey:9.2.2-alpine";

    private readonly RedisContainer _container = new RedisBuilder(Image).Build();

    public string ConnectionString => _container.GetConnectionString();

    public IConnectionMultiplexer Admin { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        Admin = await ConnectionMultiplexer.ConnectAsync(ConnectionString + ",allowAdmin=true");
    }

    public async Task DisposeAsync()
    {
        await Admin.DisposeAsync();
        await _container.DisposeAsync();
    }

    /// <summary>Keys matching <paramref name="pattern"/> (SCAN).</summary>
    public IReadOnlyList<string> Keys(string pattern) =>
        [.. Admin.GetServers().Single().Keys(pattern: pattern).Select(key => key.ToString())];
}

[CollectionDefinition(Name)]
public sealed class RedisCollection : ICollectionFixture<RedisContainerFixture>
{
    public const string Name = "redis";
}

/// <summary>
/// One Web.Bff pod on a TestServer: the real <c>AddBffAuth</c> (Data Protection ring + refresh coordination in Redis),
/// <c>AddAuthRateLimiting</c> and <c>/bff/auth/*</c>, with the pipeline order of Program.cs. The back channel goes to a
/// shared <see cref="FakeIdentity"/>. Hosts built with the same <paramref name="environment"/> prefix and Redis are pods
/// of one deployment.
/// </summary>
internal sealed class BffHost : IAsyncDisposable
{
    public const string Authority = "http://identity.test/";
    public const string Callback = "http://localhost:5173/auth/callback";

    private readonly WebApplication _app;

    private BffHost(WebApplication app, CapturingSink sink)
    {
        _app = app;
        Sink = sink;
        Client = app.GetTestClient();
    }

    public HttpClient Client { get; }

    public CapturingSink Sink { get; }

    public IServiceProvider Services => _app.Services;

    public static async Task<BffHost> StartAsync(
        string redisConnectionString,
        string environment,
        FakeIdentity identity,
        TestCertificate? certificate = null,
        IReadOnlyDictionary<string, string?>? settings = null,
        bool waitForRedis = true)
    {
        var sink = new CapturingSink();
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Observability:Elasticsearch:Enabled"] = "false",
            ["Authentication:Authority"] = Authority,
            ["Authentication:RequireHttpsMetadata"] = "false",
            ["BffAuth:ClientSecret"] = "test-secret",
            ["BffAuth:RedirectUris:0"] = Callback,
            ["BffAuth:SecureCookies"] = "false",
            ["Redis:Environment"] = environment,
            ["Redis:Cache:ConnectionString"] = redisConnectionString,
            ["Redis:Coordination:ConnectionString"] = redisConnectionString,
            ["DataProtection:CertificatePath"] = certificate?.Path,
            ["DataProtection:CertificatePassword"] = certificate?.Password,
            ["RateLimiting:SignInFlow:PermitLimit"] = "1000",
            ["RateLimiting:SignInFlowPerIp:PermitLimit"] = "1000",
            ["RateLimiting:SignInPerIp:PermitLimit"] = "1000",
            ["RateLimiting:Refresh:PermitLimit"] = "1000",
        });
        if (settings is not null)
        {
            builder.Configuration.AddInMemoryCollection(settings);
        }

        builder.AddPlatformObservability("web-bff", logger => logger.WriteTo.Sink(sink));
        builder.Services.AddBffAuth(builder.Configuration, builder.Environment);
        builder.Services.AddHttpClient<IdentityTokenClient>().ConfigurePrimaryHttpMessageHandler(() => identity);
        builder.Services.AddAuthRateLimiting(builder.Configuration);
        // /bff/auth/me needs the permission copy (Kafka in the real host); these tests never call it.
        builder.Services.AddSingleton<IPermissionChecker, NoPermissions>();

        var app = builder.Build();
        app.UsePlatformObservability();
        app.UsePlatformAuthentication();
        app.UseRateLimiter();
        app.MapBffAuthEndpoints();
        await app.StartAsync();
        if (waitForRedis)
        {
            // A pod answers 503 on the auth paths until its Coordination connection exists (created in the background).
            var connections = app.Services.GetRequiredService<IRedisConnections>();
            var deadline = DateTime.UtcNow.AddSeconds(15);
            while (!connections.IsConnected(RedisRole.Coordination) && DateTime.UtcNow < deadline)
            {
                await Task.Delay(20);
            }
        }

        return new BffHost(app, sink);
    }

    /// <summary>
    /// <c>GET /bff/auth/login</c> on this host: the sign-in cookie and the <c>state</c> sent to Identity.
    /// </summary>
    public async Task<(string SignInCookie, string State)> StartSignInAsync()
    {
        using var response = await Client.GetAsync("/bff/auth/login");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var query = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(new Uri(new Uri("http://localhost"), response.Headers.Location!).Query);
        return (Cookies.Get(response, "company.signin")!, query["state"].ToString());
    }

    /// <summary><c>POST /bff/auth/token</c> on this host with a sign-in cookie: the refresh cookie and the access token.</summary>
    public async Task<(string RefreshCookie, string AccessToken)> CompleteSignInAsync(string signInCookie, string state)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/bff/auth/token")
        {
            Content = JsonContent.Create(new { code = "code-1", state, iss = Authority }),
        };
        request.Headers.Add("Cookie", $"company.signin={signInCookie}");
        using var response = await Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<AccessTokenResponse>();
        return (Cookies.Get(response, "company.refresh")!, body!.AccessToken);
    }

    /// <summary><c>POST /bff/auth/refresh</c> with <paramref name="refreshCookie"/>.</summary>
    public Task<HttpResponseMessage> RefreshAsync(string refreshCookie, CancellationToken cancellationToken = default) =>
        PostWithCookieAsync("/bff/auth/refresh", refreshCookie, cancellationToken);

    /// <summary><c>POST /bff/auth/logout</c> with <paramref name="refreshCookie"/>.</summary>
    public Task<HttpResponseMessage> LogoutAsync(string refreshCookie) => PostWithCookieAsync("/bff/auth/logout", refreshCookie, default);

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private Task<HttpResponseMessage> PostWithCookieAsync(string path, string refreshCookie, CancellationToken cancellationToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path);
        request.Headers.Add("Cookie", $"company.refresh={refreshCookie}");
        return Client.SendAsync(request, cancellationToken);
    }
}

internal sealed class NoPermissions : IPermissionChecker
{
    public bool IsReady => true;

    public bool HasAny(System.Security.Claims.ClaimsPrincipal user, IEnumerable<string> permissions) => false;

    public IReadOnlySet<string> GetPermissions(System.Security.Claims.ClaimsPrincipal user) => new HashSet<string>();
}

/// <summary>Reads cookies from <c>Set-Cookie</c> (the TestServer client keeps none).</summary>
internal static class Cookies
{
    /// <summary>The value set for <paramref name="name"/>; empty when the response deletes it; null when not set.</summary>
    public static string? Get(HttpResponseMessage response, string name)
    {
        if (!response.Headers.TryGetValues("Set-Cookie", out var values))
        {
            return null;
        }

        var cookie = values.LastOrDefault(value => value.StartsWith(name + "=", StringComparison.Ordinal));
        return cookie?[(name.Length + 1)..].Split(';')[0];
    }
}

/// <summary>A self-signed RSA certificate in a temporary PFX file: the key ring's at-rest encryption in tests.</summary>
internal sealed class TestCertificate : IDisposable
{
    public TestCertificate()
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=Company Web.Bff Data Protection (test)", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"bff-dp-{Guid.NewGuid():N}.pfx");
        File.WriteAllBytes(Path, certificate.Export(X509ContentType.Pfx, Password));
    }

    public string Path { get; }

    public string Password { get; } = "test-pfx-password";

    public void Dispose() => File.Delete(Path);
}

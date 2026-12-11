using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;
using BB.Grpc.Client;
using Grpc.Core;
using Grpc.Net.Client;
using Integration.Contracts.V1;
using Platform.Integration.Client;
using Sales.Contracts.Internal.V1;

// Grpc.LoadBalancing.Probe: calls sales.internal.v1.SalesInternal/Ping the way a service would (AddPlatformGrpcClient:
// dns:/// + round-robin, service token, deadline, idempotent retry) and prints how the calls spread over Sales' pods.
//
//   Probe__Mode = count   Probe__Calls calls with Probe__Concurrency workers, then one RESULT line
//   Probe__Mode = load    calls for Probe__Duration; a TICK line per second (calls per pod in that second, failures)
//                         and a RESULT line with the totals and when each pod got its first call
//   Probe__Mode = auth    service-token checks against Identity and Sales (a raw channel, outside BB.Grpc on purpose)
//   Probe__Mode = integration
//                         Probe__Calls integration.v1.PartyVerification/Verify calls through Platform.Integration.Client
//                         (as Sales makes them, with Sales' machine client), then the calls each Integration.Api pod
//                         answered: grpc_server_calls_total{pod} read from every pod's /metrics before and after
//                         (Probe__MetricsHost, default integration-api; Probe__MetricsPort, default 8080)
//
// Settings as for a service: ServiceClient:*, Authentication:Authority, Grpc:Clients:sales:Address.
var builder = WebApplication.CreateSlimBuilder(args);
builder.Logging.SetMinimumLevel(LogLevel.Warning);
var tokenRequests = new TokenRequestCounter();
builder.Services.AddPlatformGrpcClient<SalesInternal.SalesInternalClient>("sales", audience: "sales", scope: "sales.internal");
builder.Services.AddSingleton(tokenRequests);
builder.Services.AddHttpClient("BB.Security.ServiceTokens").AddHttpMessageHandler(() => new CountingHandler(tokenRequests));
if (builder.Configuration["Probe:Mode"] == "integration")
{
    builder.Services.AddPlatformIntegrationClient(builder.Configuration);
}

var app = builder.Build();

var settings = app.Configuration.GetSection("Probe");
var mode = settings["Mode"] ?? "count";
var instance = Environment.MachineName;
var json = new JsonSerializerOptions { WriteIndented = false };

if (mode == "auth")
{
    return await AuthChecks.RunAsync(app.Configuration);
}

if (mode == "integration")
{
    return await IntegrationSpread.RunAsync(app.Services, settings, tokenRequests);
}

var client = app.Services.GetRequiredService<SalesInternal.SalesInternalClient>();
var concurrency = settings.GetValue("Concurrency", 4);
var perPod = new ConcurrentDictionary<string, int>();
var tick = new ConcurrentDictionary<string, int>();
var firstSeen = new ConcurrentDictionary<string, DateTimeOffset>();
var failures = new ConcurrentDictionary<string, int>();
var calls = 0;
var started = DateTimeOffset.UtcNow;
var clock = Stopwatch.StartNew();

async Task CallOnceAsync()
{
    try
    {
        var reply = await client.PingAsync(new PingRequest { Note = instance });
        perPod.AddOrUpdate(reply.Pod, 1, (_, n) => n + 1);
        tick.AddOrUpdate(reply.Pod, 1, (_, n) => n + 1);
        firstSeen.TryAdd(reply.Pod, DateTimeOffset.UtcNow);
    }
    catch (RpcException e)
    {
        failures.AddOrUpdate(e.StatusCode.ToString(), 1, (_, n) => n + 1);
        Console.WriteLine($"FAIL {DateTimeOffset.UtcNow:HH:mm:ss.fff} {e.StatusCode} {e.Status.Detail}");
    }

    Interlocked.Increment(ref calls);
}

if (mode == "count")
{
    var total = settings.GetValue("Calls", 1500);
    var next = 0;
    await Task.WhenAll(Enumerable.Range(0, concurrency).Select(async _ =>
    {
        while (Interlocked.Increment(ref next) <= total)
        {
            await CallOnceAsync();
        }
    }));
}
else
{
    var duration = settings.GetValue("Duration", TimeSpan.FromSeconds(60));
    var pause = settings.GetValue("Pause", TimeSpan.FromMilliseconds(10));
    using var stop = new CancellationTokenSource(duration);
    var reporter = Task.Run(async () =>
    {
        while (!stop.IsCancellationRequested)
        {
            await Task.Delay(1000);
            var snapshot = tick.ToArray();
            tick.Clear();
            Console.WriteLine($"TICK {DateTimeOffset.UtcNow:HH:mm:ss} {JsonSerializer.Serialize(snapshot.OrderBy(p => p.Key).ToDictionary(p => p.Key, p => p.Value), json)} failures={failures.Values.Sum()}");
        }
    });
    await Task.WhenAll(Enumerable.Range(0, concurrency).Select(async _ =>
    {
        while (!stop.IsCancellationRequested)
        {
            await CallOnceAsync();
            await Task.Delay(pause);
        }
    }));
    await reporter;
}

var result = new
{
    instance,
    mode,
    calls,
    failed = failures.Values.Sum(),
    failures,
    seconds = Math.Round(clock.Elapsed.TotalSeconds, 1),
    tokenRequests = tokenRequests.Count,
    perPod = perPod.OrderBy(p => p.Key).ToDictionary(p => p.Key, p => p.Value),
    firstSeenUtc = firstSeen.OrderBy(p => p.Value).ToDictionary(p => p.Key, p => p.Value.ToString("HH:mm:ss.fff")),
    startedUtc = started.ToString("HH:mm:ss.fff"),
};
Console.WriteLine("RESULT " + JsonSerializer.Serialize(result, json));
foreach (var (pod, count) in perPod.OrderBy(p => p.Key))
{
    Console.WriteLine($"POD {pod} {count} {firstSeen[pod]:HH:mm:ss.fff}");
}

Console.WriteLine($"TOTAL calls={calls} failed={failures.Values.Sum()} tokenRequests={tokenRequests.Count}");
return failures.IsEmpty ? 0 : 1;

internal sealed class TokenRequestCounter
{
    private int _count;

    public int Count => Volatile.Read(ref _count);

    public void Increment() => Interlocked.Increment(ref _count);
}

internal sealed class CountingHandler(TokenRequestCounter counter) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        counter.Increment();
        return base.SendAsync(request, cancellationToken);
    }
}

/// <summary>Live checks of service tokens against the real Identity and Sales (exit code = number of failed checks).</summary>
internal static class AuthChecks
{
    public static async Task<int> RunAsync(IConfiguration configuration)
    {
        var tokenEndpoint = new Uri(new Uri(configuration["Authentication:Authority"]!), "connect/token");
        var clientId = configuration["ServiceClient:ClientId"]!;
        var secret = configuration["ServiceClient:ClientSecret"]!;
        var secondSecret = configuration["Probe:SecondSecret"];
        var otherClientId = configuration["Probe:OtherClientId"];
        var otherSecret = configuration["Probe:OtherClientSecret"];
        // One pod address is enough here: the checks are about tokens, not balancing.
        var grpcAddress = configuration["Probe:DirectAddress"] ?? "http://sales-api:8081";
        using var http = new HttpClient();
        using var channel = GrpcChannel.ForAddress(grpcAddress);
        var sales = new SalesInternal.SalesInternalClient(channel);
        var failed = 0;

        async Task Check(string name, Func<Task<string>> run, string expected)
        {
            string outcome;
            try
            {
                outcome = await run();
            }
            catch (RpcException e)
            {
                outcome = "grpc:" + e.StatusCode;
            }

            var ok = outcome == expected;
            failed += ok ? 0 : 1;
            Console.WriteLine($"AUTH {(ok ? "PASS" : "FAIL")} {name}: {outcome} (expected {expected})");
        }

        async Task<(int Status, string? Token, string? Error, int? ExpiresIn)> Token(string id, string clientSecret, string scope)
        {
            using var response = await http.PostAsync(tokenEndpoint, new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "client_credentials",
                ["client_id"] = id,
                ["client_secret"] = clientSecret,
                ["scope"] = scope,
            }));
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            return ((int)response.StatusCode,
                body.TryGetProperty("access_token", out var t) ? t.GetString() : null,
                body.TryGetProperty("error", out var e) ? e.GetString() : null,
                body.TryGetProperty("expires_in", out var x) ? x.GetInt32() : null);
        }

        async Task<string> Ping(string? token)
        {
            var headers = new Metadata();
            if (token is not null)
            {
                headers.Add("authorization", "Bearer " + token);
            }

            var reply = await sales.PingAsync(new PingRequest(), headers, DateTime.UtcNow.AddSeconds(5));
            return "ok:" + reply.Caller;
        }

        // The token's own claims, read without checking the signature (Sales checks that): expires_in in the
        // response is rounded down by a second, so the lifetime is exp - iat.
        static string Shape(string? token)
        {
            if (token is null)
            {
                return "no-token";
            }

            var part = token.Split('.')[1].Replace('-', '+').Replace('_', '/');
            using var claims = JsonDocument.Parse(Convert.FromBase64String(part.PadRight(part.Length + ((4 - (part.Length % 4)) % 4), '=')));
            var root = claims.RootElement;
            var aud = root.GetProperty("aud");
            var audience = aud.ValueKind == JsonValueKind.Array ? string.Join(",", aud.EnumerateArray().Select(a => a.GetString())) : aud.GetString();
            return $"life={root.GetProperty("exp").GetInt64() - root.GetProperty("iat").GetInt64()} use={root.GetProperty("token_use").GetString()} aud={audience}";
        }

        var primary = await Token(clientId, secret, "sales.internal");
        await Check("token with the primary secret: 5 minutes, token_use=service, aud=sales", () => Task.FromResult($"{primary.Status} {Shape(primary.Token)}"), "200 life=300 use=service aud=sales");
        await Check("Ping with that service token", () => Ping(primary.Token), "ok:" + clientId);
        if (!string.IsNullOrEmpty(secondSecret))
        {
            var second = await Token(clientId, secondSecret, "sales.internal");
            await Check("token with the second (rotation) secret", () => Task.FromResult(second.Status.ToString(System.Globalization.CultureInfo.InvariantCulture)), "200");
        }

        var wrong = await Token(clientId, "not-the-secret", "sales.internal");
        await Check("wrong secret is refused", () => Task.FromResult(wrong.Error ?? "none"), "invalid_client");
        var notAllowed = await Token(clientId, secret, "integration.invoke");
        // OpenIddict's own scope-permission check answers first, with invalid_request; the token endpoint's
        // invalid_scope is the second line, for a scope the client has permission for but not in MachineClients.
        await Check("scope not granted to the client is refused", () => Task.FromResult(notAllowed.Error ?? "none"), "invalid_request");
        await Check("Ping without a token is refused", () => Ping(null), "grpc:Unauthenticated");
        await Check("Ping with a garbage token is refused", () => Ping("not.a.jwt"), "grpc:Unauthenticated");
        if (!string.IsNullOrEmpty(otherClientId) && !string.IsNullOrEmpty(otherSecret))
        {
            var other = await Token(otherClientId, otherSecret, "integration.invoke");
            await Check("Ping with a service token for another service (aud integration) is refused", () => Ping(other.Token), "grpc:Unauthenticated");
        }

        Console.WriteLine($"AUTH RESULT failed={failed}");
        return failed;
    }
}

/// <summary>
/// Sales' calls to Integration spread over Integration.Api's pods (docs/INTEGRATION-PLAN.md phase I3): the probe calls
/// through <see cref="IIntegrationClient"/> with Sales' machine client and reads each pod's own count of answered
/// PartyVerification calls from its /metrics (every address the DNS name returns), before and after.
/// </summary>
internal static class IntegrationSpread
{
    public static async Task<int> RunAsync(IServiceProvider services, IConfiguration settings, TokenRequestCounter tokens)
    {
        var client = services.GetRequiredService<IIntegrationClient>();
        var total = settings.GetValue("Calls", 1000);
        var concurrency = settings.GetValue("Concurrency", 8);
        var host = settings["MetricsHost"] ?? "integration-api";
        var port = settings.GetValue("MetricsPort", 8080);
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };

        var before = await CountsAsync(http, host, port);
        var outcomes = new ConcurrentDictionary<string, int>();
        var next = 0;
        var clock = Stopwatch.StartNew();
        await Task.WhenAll(Enumerable.Range(0, concurrency).Select(async _ =>
        {
            int n;
            while ((n = Interlocked.Increment(ref next)) <= total)
            {
                // Valid test numbers: never ending 000 / 503 / 999 (the mock partner's special endings).
                var taxNumber = $"3{n % 1_000_000:D6}{(n % 7) + 1}11";
                var result = await client.PartyVerification.VerifyAsync(new VerifyRequest { TaxNumber = taxNumber, CountryCode = "SA" }, CancellationToken.None);
                outcomes.AddOrUpdate(result.Outcome.ToString(), 1, (_, c) => c + 1);
            }
        }));
        clock.Stop();
        await Task.Delay(TimeSpan.FromSeconds(1));
        var after = await CountsAsync(http, host, port);

        var perPod = after.ToDictionary(p => p.Key, p => p.Value - before.GetValueOrDefault(p.Key));
        var answered = perPod.Values.Sum();
        Console.WriteLine("RESULT " + JsonSerializer.Serialize(new
        {
            mode = "integration",
            calls = total,
            seconds = Math.Round(clock.Elapsed.TotalSeconds, 1),
            outcomes,
            tokenRequests = tokens.Count,
            perPod,
        }));
        foreach (var (pod, count) in perPod.OrderBy(p => p.Key))
        {
            Console.WriteLine($"POD {pod} {count} {(answered == 0 ? 0 : 100.0 * count / answered):F1}%");
        }

        return outcomes.Keys.All(o => o == nameof(IntegrationOutcome.Success)) && perPod.Count > 1 && perPod.Values.All(c => c > 0) ? 0 : 1;
    }

    /// <summary>pod → PartyVerification calls it answered, from every address of <paramref name="host"/>.</summary>
    private static async Task<Dictionary<string, long>> CountsAsync(HttpClient http, string host, int port)
    {
        var counts = new Dictionary<string, long>(StringComparer.Ordinal);
        foreach (var address in await System.Net.Dns.GetHostAddressesAsync(host))
        {
            var text = await http.GetStringAsync(new Uri($"http://{address}:{port}/metrics"));
            foreach (var line in text.Split('\n'))
            {
                if (!line.StartsWith("grpc_server_calls_total{", StringComparison.Ordinal) || !line.Contains("integration.v1.PartyVerification", StringComparison.Ordinal))
                {
                    continue;
                }

                var podStart = line.IndexOf("pod=\"", StringComparison.Ordinal) + 5;
                var pod = line[podStart..line.IndexOf('"', podStart)];
                var value = (long)double.Parse(line[(line.LastIndexOf('}') + 1)..].Trim().Split(' ')[0], System.Globalization.CultureInfo.InvariantCulture);
                counts[pod] = counts.GetValueOrDefault(pod) + value;
            }
        }

        return counts;
    }
}

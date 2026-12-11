using System.Collections.Concurrent;
using System.Net;
using BB.Grpc.Client;
using BB.Grpc.Tests.Support;
using BB.Grpc.Tests.V1;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace BB.Grpc.Tests;

/// <summary>
/// The client side of BB.Grpc against three real "pods" (Kestrel on 127.0.0.1-3, one shared gRPC port), as a caller
/// sees a headless Service (docs/INTEGRATION-PLAN.md §5.2, §5.3).
/// </summary>
public sealed class ClientTests : IAsyncLifetime
{
    private readonly List<TestGrpcServer> _pods = [];
    private readonly FakeServiceTokenProvider _tokens = new();
    private int _grpcPort;

    public async Task InitializeAsync()
    {
        _grpcPort = TestGrpcServer.FreePort();
        foreach (var n in new[] { 1, 2, 3 })
        {
            _pods.Add(await TestGrpcServer.StartAsync($"pod-{n}", IPAddress.Parse($"127.0.0.{n}"), _grpcPort));
        }
    }

    public async Task DisposeAsync()
    {
        foreach (var pod in _pods)
        {
            await pod.DisposeAsync();
        }
    }

    private string Address => $"static:///echo-target:{_grpcPort}";

    private IReadOnlyList<IPEndPoint> Endpoints() => [.. _pods.Select(p => new IPEndPoint(p.Address, p.GrpcPort))];

    [Fact]
    public async Task Calls_are_spread_round_robin_over_every_pod_not_stuck_to_one_connection()
    {
        await using var provider = TestClient.Create(Address, _tokens, Endpoints);
        var client = provider.GetRequiredService<Echo.EchoClient>();
        await WarmUp(client);

        var served = new ConcurrentDictionary<string, int>();
        for (var i = 0; i < 300; i++)
        {
            var reply = await client.WhoAsync(new WhoRequest());
            served.AddOrUpdate(reply.Server, 1, (_, n) => n + 1);
        }

        Assert.Equal(3, served.Count);
        // Round-robin over ready pods: 100 each, give or take the warm-up.
        Assert.All(served.Values, count => Assert.InRange(count, 90, 110));
    }

    [Fact]
    public async Task Every_call_carries_a_service_token_from_the_provider()
    {
        await using var provider = TestClient.Create(Address, _tokens, Endpoints);
        var client = provider.GetRequiredService<Echo.EchoClient>();

        var reply = await client.WhoAsync(new WhoRequest());

        Assert.Equal("caller-api", reply.Caller);
        Assert.True(_tokens.Requests >= 1);
    }

    [Fact]
    public async Task A_call_without_a_deadline_gets_the_target_timeout()
    {
        await using var provider = TestClient.Create(Address, _tokens, Endpoints, settings: new Dictionary<string, string?>
        {
            [$"Grpc:Clients:{TestClient.Target}:Timeout"] = "00:00:00.300",
        });
        var client = provider.GetRequiredService<Echo.EchoClient>();

        var error = await Assert.ThrowsAsync<RpcException>(() => client.SlowAsync(new WhoRequest { DelayMs = 3000 }).ResponseAsync);

        Assert.Equal(StatusCode.DeadlineExceeded, error.StatusCode);
    }

    [Fact]
    public async Task Idempotent_calls_do_not_fail_when_a_pod_stops_under_load()
    {
        await using var provider = TestClient.Create(Address, _tokens, Endpoints);
        var client = provider.GetRequiredService<Echo.EchoClient>();
        await WarmUp(client);

        var failures = new ConcurrentBag<StatusCode>();
        var calls = 0;
        using var stop = new CancellationTokenSource();
        var load = Enumerable.Range(0, 8).Select(async _ =>
        {
            while (!stop.IsCancellationRequested)
            {
                try
                {
                    await client.WhoAsync(new WhoRequest { DelayMs = 5 });
                }
                catch (RpcException e)
                {
                    failures.Add(e.StatusCode);
                }

                Interlocked.Increment(ref calls);
            }
        }).ToList();

        await Task.Delay(500);
        Assert.True(_pods[1].Served > 0, "the pod to stop got no calls before it stopped");
        // Graceful stop, as on SIGTERM: GOAWAY, running calls finish, new connections are refused.
        await _pods[1].StopAsync();
        await Task.Delay(1500);
        stop.Cancel();
        await Task.WhenAll(load);

        Assert.True(calls > 100, $"only {calls} calls");
        Assert.Empty(failures);
    }

    [Fact]
    public async Task The_circuit_opens_when_the_target_keeps_failing()
    {
        // Nothing listens there: every call fails with UNAVAILABLE.
        var dead = new IPEndPoint(IPAddress.Parse("127.0.0.9"), TestGrpcServer.FreePort());
        await using var provider = TestClient.Create($"static:///dead:{dead.Port}", _tokens, () => [dead], settings: new Dictionary<string, string?>
        {
            [$"Grpc:Clients:{TestClient.Target}:CircuitBreaker:MinimumThroughput"] = "5",
        });
        var client = provider.GetRequiredService<Echo.EchoClient>();

        RpcException? last = null;
        for (var i = 0; i < 10; i++)
        {
            last = await Assert.ThrowsAsync<RpcException>(() => client.WriteAsync(new WhoRequest()).ResponseAsync);
        }

        Assert.Equal(StatusCode.Unavailable, last!.StatusCode);
        Assert.Contains("circuit", last.Status.Detail, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Idempotent_methods_are_read_from_the_proto_options()
    {
        var registration = new GrpcClientRegistration("echo", "test", "test.internal");

        registration.AddIdempotentMethodsOf(typeof(Echo.EchoClient));

        Assert.Equal(
            [("test.v1.Echo", "Slow"), ("test.v1.Echo", "Who")],
            registration.IdempotentMethods.Order().ToList());
    }

    [Fact]
    public void The_retry_policy_covers_only_idempotent_methods_and_only_UNAVAILABLE()
    {
        var registration = new GrpcClientRegistration("echo", "test", "test.internal");
        registration.AddIdempotentMethodsOf(typeof(Echo.EchoClient));

        var config = PlatformGrpcChannels.CreateServiceConfig(registration, new GrpcClientOptions());

        Assert.IsType<global::Grpc.Net.Client.Configuration.RoundRobinConfig>(Assert.Single(config.LoadBalancingConfigs));
        var method = Assert.Single(config.MethodConfigs);
        Assert.Equal(["Slow", "Who"], method.Names.Select(n => n.Method).Order());
        Assert.Equal([StatusCode.Unavailable], method.RetryPolicy!.RetryableStatusCodes);
    }

    [Theory]
    [InlineData("Production", "http://sales-api:8081", false)]
    [InlineData("Production", "dns:///sales-api-grpc.company.svc.cluster.local:8081", true)]
    [InlineData("Staging", "static:///sales-api:8081", false)]
    [InlineData("Development", "http://localhost:5086", true)]
    public void Outside_Development_only_a_dns_address_is_accepted(string environment, string address, bool accepted)
    {
        using var provider = TestClient.Create(address, _tokens, environment: environment);

        if (accepted)
        {
            Assert.Equal(address, provider.ValidatedOptions().Address);
        }
        else
        {
            var error = Assert.Throws<OptionsValidationException>(() => provider.ValidatedOptions());
            Assert.Contains("dns:///", error.Message, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void A_handler_with_several_HTTP2_connections_and_keep_alive_pings_is_used()
    {
        using var handler = PlatformGrpcChannels.CreateHandler();

        Assert.True(handler.EnableMultipleHttp2Connections);
        Assert.Equal(TimeSpan.FromSeconds(60), handler.KeepAlivePingDelay);
        Assert.Equal(TimeSpan.FromSeconds(30), handler.KeepAlivePingTimeout);
        Assert.Equal(Timeout.InfiniteTimeSpan, handler.PooledConnectionIdleTimeout);
    }

    /// <summary>Until every pod has a ready sub-connection (they connect in the background after the first call).</summary>
    private async Task WarmUp(Echo.EchoClient client)
    {
        var seen = new HashSet<string>();
        for (var i = 0; i < 200 && seen.Count < _pods.Count; i++)
        {
            seen.Add((await client.WhoAsync(new WhoRequest())).Server);
            await Task.Delay(5);
        }
    }
}

using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using BB.Observability.Logging;
using BB.Observability.Tests.Support;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BB.Observability.Tests;

/// <summary>A service never fails to start or answer because of Elasticsearch (LOGGING-PLAN §5 item 1).</summary>
public class ElasticsearchUnavailableTests
{
    [Fact]
    public async Task Service_starts_and_answers_with_elasticsearch_unreachable()
    {
        var sink = new CapturingSink();
        var started = Stopwatch.StartNew();
        // A real Kestrel server, as in production.
        await using var app = await TestService.StartAsync(sink, Settings(UnusedPort()), useTestServer: false);
        Assert.True(started.Elapsed < TimeSpan.FromSeconds(10), $"Startup took {started.Elapsed}.");
        using var client = new HttpClient { BaseAddress = new Uri(Address(app)) };

        for (var i = 0; i < 20; i++)
        {
            var call = Stopwatch.StartNew();
            var response = await client.GetAsync($"/customers/{i}");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.True(call.Elapsed < TimeSpan.FromSeconds(2), $"Request {i} took {call.Elapsed}.");
        }

        Assert.Equal(20, sink.RequestLines.Count);
    }

    [Fact]
    public async Task Full_buffer_drops_new_lines_instead_of_waiting()
    {
        var sink = new CapturingSink();
        var settings = Settings(UnusedPort());
        settings["Observability:Elasticsearch:BufferSize"] = "100";
        await using var app = await TestService.StartAsync(sink, settings);
        var logger = app.Services.GetRequiredService<ILogger<ElasticsearchUnavailableTests>>();
        var diagnostics = app.Services.GetRequiredService<ElasticsearchSinkDiagnostics>();

        var watch = Stopwatch.StartNew();
        for (var i = 0; i < 20_000; i++)
        {
            logger.LogInformation("Line {Number}", i);
        }

        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(10), $"Writing took {watch.Elapsed}.");
        Assert.True(diagnostics.Dropped > 0, "Expected dropped events with a 100-event buffer and no Elasticsearch.");
        // The other sinks (console, here the capturing sink) still got every line.
        Assert.Equal(20_000, sink.Events.Count(e => e.MessageTemplate.Text == "Line {Number}"));
    }

    private static Dictionary<string, string?> Settings(int port) => new()
    {
        ["Observability:Elasticsearch:Enabled"] = "true",
        ["Observability:Elasticsearch:Endpoints:0"] = $"http://127.0.0.1:{port}",
        ["Observability:Elasticsearch:Username"] = "company-logs-writer",
        ["Observability:Elasticsearch:Password"] = "not-used",
    };

    /// <summary>A local port nothing listens on: connections are refused, like a stopped Elasticsearch container.</summary>
    private static int UnusedPort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static string Address(WebApplication app) =>
        app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
}

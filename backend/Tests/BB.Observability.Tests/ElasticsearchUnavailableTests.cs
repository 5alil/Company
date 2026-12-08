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

    [Fact]
    public async Task A_batch_that_cannot_be_delivered_is_counted_once_with_its_events()
    {
        var sink = new CapturingSink();
        await using var app = await TestService.StartAsync(sink, Settings(UnusedPort()));
        var logger = app.Services.GetRequiredService<ILogger<ElasticsearchUnavailableTests>>();
        var diagnostics = app.Services.GetRequiredService<ElasticsearchSinkDiagnostics>();
        var before = diagnostics.LostEvents;

        for (var i = 0; i < 10; i++)
        {
            logger.LogInformation("Undeliverable line {Number}", i);
        }

        // Refused connections fail fast; the batch is tried twice (ExportMaxRetries = 1) and then given up.
        var watch = Stopwatch.StartNew();
        while (diagnostics.LostEvents - before < 10 && watch.Elapsed < TimeSpan.FromSeconds(30))
        {
            await Task.Delay(100);
        }

        Assert.True(diagnostics.LostEvents - before >= 10, $"Lost events: {diagnostics.LostEvents - before}.");
        // Each lost batch once, not once per attempt: never more batches than events.
        Assert.InRange(diagnostics.LostBatches, 1, diagnostics.LostEvents);
        Assert.Equal(0, diagnostics.Dropped);
    }

    [Fact]
    public void The_minute_report_sums_up_and_resets()
    {
        using var diagnostics = new ElasticsearchSinkDiagnostics();
        Assert.Null(diagnostics.Report());

        diagnostics.OnDropped();
        diagnostics.OnDropped();
        diagnostics.OnAttemptFailed("refused");
        diagnostics.OnAttemptFailed("refused");
        diagnostics.OnBatchLost(500);
        diagnostics.OnBatchLost(7);
        diagnostics.OnRejected("document rejected (400): mapper_parsing_exception …");

        Assert.Equal(
            "Elasticsearch log sink: 2 log events dropped (buffer full), 507 log events in 2 batches not delivered and 1 documents rejected in the last minute. Last error: document rejected (400): mapper_parsing_exception …",
            diagnostics.Report());
        Assert.Null(diagnostics.Report());
    }

    [Theory]
    [InlineData("2026-12-08T16:39:27Z Elastic.Serilog.Sinks.ElasticsearchSink`1[X]: Failure to export events over to Elasticsearch. (Permanent, 500 events)", true)]
    [InlineData("2026-12-08T16:39:27Z Elastic.Serilog.Sinks.ElasticsearchSink`1[X]: Failure to push event over the channel.", true)]
    [InlineData("2026-12-08T16:40:16Z Elasticsearch log sink: 0 log events dropped (buffer full), 500 log events in 1 batches not delivered", false)]
    [InlineData("2026-12-08T16:40:16Z Exception while emitting periodic batch from Serilog.Sinks.X", false)]
    public void Only_the_sinks_per_batch_lines_are_kept_off_the_console(string message, bool hidden) =>
        Assert.Equal(hidden, PlatformLoggerFactory.IsCountedSinkFailure(message));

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

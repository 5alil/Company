using System.Net;
using BB.Observability.Metrics;
using BB.Observability.Tests.Support;
using Microsoft.AspNetCore.TestHost;

namespace BB.Observability.Tests;

/// <summary>Round-3 A-08: the Prometheus endpoint every service gets from UsePlatformObservability.</summary>
public class MetricsTests
{
    [Fact]
    public async Task Metrics_show_requests_per_route_and_the_runtime()
    {
        var sink = new CapturingSink();
        await using var app = await TestService.StartAsync(sink);
        var client = app.GetTestClient();

        await client.GetAsync("/customers/42");
        var body = await ScrapeAsync(client);

        Assert.Contains("http_server_request_duration_seconds_bucket{", body, StringComparison.Ordinal);
        Assert.Contains("http_route=\"/customers/{id}\"", body, StringComparison.Ordinal);
        Assert.Contains("dotnet_gc_heap_total_allocated_bytes", body, StringComparison.Ordinal);
        Assert.Contains("service_name=\"sales\"", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Scrapes_get_no_request_line()
    {
        var sink = new CapturingSink();
        await using var app = await TestService.StartAsync(sink);

        await ScrapeAsync(app.GetTestClient());

        Assert.Empty(sink.RequestLines);
    }

    [Theory]
    [InlineData("X-Forwarded-For", "203.0.113.7")]
    [InlineData("X-Forwarded-Host", "app.example.com")]
    [InlineData("Forwarded", "for=203.0.113.7")]
    public async Task A_request_that_came_through_a_proxy_gets_404(string header, string value)
    {
        var sink = new CapturingSink();
        await using var app = await TestService.StartAsync(sink);
        using var request = new HttpRequestMessage(HttpMethod.Get, PlatformMetrics.ScrapePath);
        request.Headers.TryAddWithoutValidation(header, value);

        var response = await app.GetTestClient().SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private static async Task<string> ScrapeAsync(HttpClient client)
    {
        var response = await client.GetAsync(PlatformMetrics.ScrapePath);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadAsStringAsync();
    }
}

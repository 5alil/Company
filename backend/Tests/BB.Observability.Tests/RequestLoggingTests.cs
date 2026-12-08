using System.Net;
using BB.Observability.Logging;
using BB.Observability.Tests.Support;
using Microsoft.AspNetCore.TestHost;
using Serilog.Events;

namespace BB.Observability.Tests;

public class RequestLoggingTests
{
    [Fact]
    public async Task Successful_request_writes_one_information_line_with_the_http_fields()
    {
        var sink = new CapturingSink();
        await using var app = await TestService.StartAsync(sink);

        var response = await app.GetTestClient().GetAsync("/customers/42");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var line = Assert.Single(sink.RequestLines);
        Assert.Equal(LogEventLevel.Information, line.Level);
        Assert.StartsWith("HTTP GET /customers/{id} answered 200 in ", EcsFormatting.RenderLiteral(line));
        Assert.Equal("GET", CapturingSink.Scalar(line, LogFields.HttpRequestMethod));
        Assert.Equal("/customers/42", CapturingSink.Scalar(line, LogFields.UrlPath));
        Assert.Equal("/customers/{id}", CapturingSink.Scalar(line, LogFields.HttpRoute));
        Assert.Equal("200", CapturingSink.Scalar(line, LogFields.HttpResponseStatusCode));
        Assert.True(long.Parse(CapturingSink.Scalar(line, LogFields.EventDuration)!) > 0);
    }

    [Fact]
    public async Task Client_errors_are_information()
    {
        var sink = new CapturingSink();
        await using var app = await TestService.StartAsync(sink);

        var response = await app.GetTestClient().GetAsync("/no-such-route");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var line = Assert.Single(sink.RequestLines);
        Assert.Equal(LogEventLevel.Information, line.Level);
        Assert.Equal("404", CapturingSink.Scalar(line, LogFields.HttpResponseStatusCode));
        Assert.Null(CapturingSink.Scalar(line, LogFields.HttpRoute));
    }

    [Fact]
    public async Task Server_errors_are_warning_and_the_exception_is_one_error()
    {
        var sink = new CapturingSink();
        await using var app = await TestService.StartAsync(sink);

        var response = await app.GetTestClient().GetAsync("/fail");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var line = Assert.Single(sink.RequestLines);
        Assert.Equal(LogEventLevel.Warning, line.Level);
        Assert.Equal("500", CapturingSink.Scalar(line, LogFields.HttpResponseStatusCode));
        var error = Assert.Single(sink.Events, e => e.Level == LogEventLevel.Error);
        Assert.IsType<InvalidOperationException>(error.Exception);
    }

    [Theory]
    [InlineData("/health")]
    [InlineData("/health/ready")]
    [InlineData("/openapi/v1.json")]
    public async Task Excluded_paths_write_no_line(string path)
    {
        var sink = new CapturingSink();
        await using var app = await TestService.StartAsync(sink);

        await app.GetTestClient().GetAsync(path);

        Assert.Empty(sink.RequestLines);
    }

    [Fact]
    public async Task Exclusion_is_by_path_segment()
    {
        var sink = new CapturingSink();
        await using var app = await TestService.StartAsync(sink);

        await app.GetTestClient().GetAsync("/healthz");

        Assert.Single(sink.RequestLines);
    }

    [Fact]
    public async Task Configured_exclude_paths_replace_the_defaults()
    {
        var sink = new CapturingSink();
        await using var app = await TestService.StartAsync(sink, new Dictionary<string, string?>
        {
            ["Observability:RequestLogging:ExcludePaths:0"] = "/customers",
        });

        await app.GetTestClient().GetAsync("/customers/1");
        await app.GetTestClient().GetAsync("/health");

        var line = Assert.Single(sink.RequestLines);
        Assert.Equal("/health", CapturingSink.Scalar(line, LogFields.UrlPath));
    }

    [Fact]
    public async Task Request_logging_can_be_switched_off()
    {
        var sink = new CapturingSink();
        await using var app = await TestService.StartAsync(sink, new Dictionary<string, string?>
        {
            ["Observability:RequestLogging:Enabled"] = "false",
        });

        await app.GetTestClient().GetAsync("/customers/1");

        Assert.Empty(sink.RequestLines);
    }

    [Theory]
    [InlineData("/connect/authorize?client_id=web-bff&code_challenge=secret-challenge&state=secret-state")]
    [InlineData("/customers/7?token=secret-token")]
    public async Task Query_strings_headers_and_cookies_are_never_logged(string url)
    {
        var sink = new CapturingSink();
        await using var app = await TestService.StartAsync(sink);
        var client = app.GetTestClient();
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Add("Authorization", "Bearer secret-access-token");
        request.Headers.Add("Cookie", "session=secret-cookie");

        await client.SendAsync(request);

        var line = Assert.Single(sink.RequestLines);
        Assert.DoesNotContain("?", CapturingSink.Scalar(line, LogFields.UrlPath));
        foreach (var logEvent in sink.Events)
        {
            Assert.DoesNotContain("secret", CapturingSink.Everything(logEvent), StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task Request_line_is_filtered_by_logging_levels()
    {
        var sink = new CapturingSink();
        await using var app = await TestService.StartAsync(sink, new Dictionary<string, string?>
        {
            ["Logging:LogLevel:BB.Observability.RequestLogging"] = "Warning",
        });

        await app.GetTestClient().GetAsync("/customers/1");
        await app.GetTestClient().GetAsync("/fail");

        var line = Assert.Single(sink.RequestLines);
        Assert.Equal("500", CapturingSink.Scalar(line, LogFields.HttpResponseStatusCode));
    }
}

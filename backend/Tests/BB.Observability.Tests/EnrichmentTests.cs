using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;
using BB.Observability.Logging;
using BB.Observability.Tests.Support;
using Elastic.CommonSchema.Serilog;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BB.Observability.Tests;

public class EnrichmentTests
{
    private const string TraceId = "4bf92f3577b34da6a3ce929d0e0e4736";
    private const string TraceParent = "00-" + TraceId + "-00f067aa0ba902b7-01";

    [Fact]
    public async Task Every_line_carries_the_service_fields()
    {
        var sink = new CapturingSink();
        await using var app = await TestService.StartAsync(sink, serviceName: "inventory");

        app.Services.GetRequiredService<ILogger<EnrichmentTests>>().LogInformation("Something happened to {WarehouseId}", 7);

        var line = Assert.Single(sink.Events, e => e.MessageTemplate.Text == "Something happened to {WarehouseId}");
        Assert.Equal("inventory", CapturingSink.Scalar(line, LogFields.ServiceName));
        Assert.Equal("development", CapturingSink.Scalar(line, LogFields.ServiceEnvironment));
        Assert.Equal(Environment.MachineName, CapturingSink.Scalar(line, LogFields.HostName));
        Assert.False(string.IsNullOrEmpty(CapturingSink.Scalar(line, LogFields.ServiceVersion)));
        Assert.Equal("7", CapturingSink.Scalar(line, "WarehouseId"));
    }

    [Fact]
    public async Task Request_lines_carry_the_incoming_trace_and_the_signed_in_user()
    {
        var sink = new CapturingSink();
        await using var app = await TestService.StartAsync(sink);
        var request = new HttpRequestMessage(HttpMethod.Get, "/customers/1");
        request.Headers.Add("traceparent", TraceParent);
        request.Headers.Add(TestService.UserHeader, "3f2a7c1e-0000-4000-8000-000000000001");

        await app.GetTestClient().SendAsync(request);

        var line = Assert.Single(sink.RequestLines);
        Assert.Equal(TraceId, CapturingSink.Scalar(line, LogFields.TraceId));
        Assert.Matches("^[0-9a-f]{16}$", CapturingSink.Scalar(line, LogFields.SpanId));
        Assert.Equal("3f2a7c1e-0000-4000-8000-000000000001", CapturingSink.Scalar(line, LogFields.UserId));
        // The user is user.id only: no name or email from the token (LOGGING-PLAN §11).
        Assert.DoesNotContain("Alice", CapturingSink.Everything(line));
        Assert.DoesNotContain("alice@example.com", CapturingSink.Everything(line));
    }

    [Fact]
    public async Task Anonymous_requests_have_no_user_id_and_a_new_trace()
    {
        var sink = new CapturingSink();
        await using var app = await TestService.StartAsync(sink);

        await app.GetTestClient().GetAsync("/customers/1");

        var line = Assert.Single(sink.RequestLines);
        Assert.Null(CapturingSink.Scalar(line, LogFields.UserId));
        Assert.Matches("^[0-9a-f]{32}$", CapturingSink.Scalar(line, LogFields.TraceId));
    }

    [Fact]
    public async Task Work_outside_a_request_has_the_current_activity_trace_and_no_user()
    {
        var sink = new CapturingSink();
        await using var app = await TestService.StartAsync(sink);
        using var activity = new Activity("background-run").Start();

        app.Services.GetRequiredService<ILogger<EnrichmentTests>>().LogInformation("Background work");

        var line = Assert.Single(sink.Events, e => e.MessageTemplate.Text == "Background work");
        Assert.Equal(activity.TraceId.ToHexString(), CapturingSink.Scalar(line, LogFields.TraceId));
        Assert.Null(CapturingSink.Scalar(line, LogFields.UserId));
    }

    [Theory]
    [InlineData("/fail", 500)]
    [InlineData("/no-such-route", 404)]
    public async Task Problem_details_trace_id_is_the_bare_trace_id(string path, int status)
    {
        var sink = new CapturingSink();
        await using var app = await TestService.StartAsync(sink);
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Add("traceparent", TraceParent);

        var response = await app.GetTestClient().SendAsync(request);

        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(TraceId, ((JsonElement)problem!.Extensions["traceId"]!).GetString());
        // No exception detail in the answer.
        Assert.DoesNotContain("boom", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Ecs_document_has_the_fields_in_their_ecs_places()
    {
        var sink = new CapturingSink();
        await using var app = await TestService.StartAsync(sink);
        var request = new HttpRequestMessage(HttpMethod.Get, "/customers/1");
        request.Headers.Add("traceparent", TraceParent);
        request.Headers.Add(TestService.UserHeader, "user-1");
        await app.GetTestClient().SendAsync(request);
        var line = Assert.Single(sink.RequestLines);

        var json = Format(line);

        var document = JsonDocument.Parse(json).RootElement;
        Assert.StartsWith("HTTP GET /customers/{id} answered 200 in ", document.GetProperty("message").GetString());
        Assert.Equal("Information", document.GetProperty("log.level").GetString());
        Assert.Equal(TraceId, document.GetProperty("trace.id").GetString());
        Assert.Equal("/customers/{id}", document.GetProperty("http.route").GetString());
        Assert.Equal("sales", document.GetProperty("service").GetProperty("name").GetString());
        Assert.Equal("user-1", document.GetProperty("user").GetProperty("id").GetString());
        // The operating system account is not the user.
        Assert.False(document.GetProperty("user").TryGetProperty("name", out _));
        Assert.Equal("/customers/1", document.GetProperty("url").GetProperty("path").GetString());
        Assert.True(document.GetProperty("event").GetProperty("duration").GetInt64() > 0);
        Assert.Contains("\"response.status_code\":200", json);
        Assert.False(document.GetProperty("labels").TryGetProperty("TraceId", out _));
    }

    [Fact]
    public async Task Elasticsearch_sink_serialization_keeps_the_ecs_names()
    {
        var sink = new CapturingSink();
        await using var app = await TestService.StartAsync(sink);
        await app.GetTestClient().GetAsync("/customers/1");
        var line = Assert.Single(sink.RequestLines);
        var document = LogEventConverter.ConvertToEcs(line, EcsFormatting.Configuration());

        // What the sink sends: the document serialized with System.Text.Json, not the console formatter.
        var json = JsonSerializer.Serialize(document);

        var root = JsonDocument.Parse(json).RootElement;
        Assert.Equal("Information", root.GetProperty("log.level").GetString());
        Assert.Equal("/customers/{id}", root.GetProperty("http.route").GetString());
        Assert.Equal("9.0.0", root.GetProperty("ecs.version").GetString());
        Assert.DoesNotContain("HttpRoute", json);
    }

    private static string Format(Serilog.Events.LogEvent logEvent)
    {
        var writer = new StringWriter();
        new EcsTextFormatter<PlatformLogDocument>(EcsFormatting.Configuration()).Format(logEvent, writer);
        return writer.ToString();
    }
}

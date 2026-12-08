using BB.Observability.Logging;
using BB.Observability.Tests.Support;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BB.Observability.Tests;

public class ConfigurationTests
{
    [Fact]
    public void Default_settings_are_valid()
    {
        var result = new ObservabilityOptionsValidator().Validate(null, new ObservabilityOptions());

        Assert.True(result.Succeeded);
    }

    [Fact]
    public void Enabled_sink_with_user_and_password_is_valid()
    {
        var result = new ObservabilityOptionsValidator().Validate(null, Elasticsearch(es =>
        {
            es.Username = "company-logs-writer";
            es.Password = "pw";
        }));

        Assert.True(result.Succeeded);
    }

    [Fact]
    public void Enabled_sink_with_api_key_is_valid()
    {
        var result = new ObservabilityOptionsValidator().Validate(null, Elasticsearch(es => es.ApiKey = "key"));

        Assert.True(result.Succeeded);
    }

    [Theory]
    [InlineData("no endpoint")]
    [InlineData("bad endpoint")]
    [InlineData("no credentials")]
    [InlineData("both credentials")]
    [InlineData("no password")]
    [InlineData("tiny buffer")]
    public void Invalid_sink_settings_fail(string problem)
    {
        var options = Elasticsearch(es =>
        {
            es.Username = "company-logs-writer";
            es.Password = "pw";
            switch (problem)
            {
                case "no endpoint": es.Endpoints.Clear(); break;
                case "bad endpoint": es.Endpoints[0] = "localhost:9200"; break;
                case "no credentials": es.Username = null; break;
                case "both credentials": es.ApiKey = "key"; break;
                case "no password": es.Password = ""; break;
                case "tiny buffer": es.BufferSize = 10; break;
            }
        });

        var result = new ObservabilityOptionsValidator().Validate(null, options);

        Assert.True(result.Failed);
    }

    [Fact]
    public void Exclude_paths_must_start_with_a_slash()
    {
        var options = new ObservabilityOptions();
        options.RequestLogging.ExcludePaths.Add("health");

        Assert.True(new ObservabilityOptionsValidator().Validate(null, options).Failed);
    }

    [Fact]
    public void Invalid_settings_stop_the_service_at_startup()
    {
        var builder = Builder(new Dictionary<string, string?>
        {
            ["Observability:Elasticsearch:Enabled"] = "true",
        });

        var exception = Assert.Throws<OptionsValidationException>(() => builder.AddPlatformObservability("sales"));
        Assert.Contains("Endpoints", exception.Message);
    }

    [Fact]
    public void Unknown_console_format_stops_the_service_at_startup()
    {
        var builder = Builder(new Dictionary<string, string?> { ["Observability:Console:Format"] = "Xml" });

        Assert.ThrowsAny<InvalidOperationException>(() => builder.AddPlatformObservability("sales"));
    }

    [Fact]
    public async Task Ecs_console_format_starts()
    {
        var sink = new CapturingSink();
        await using var app = await TestService.StartAsync(sink, new Dictionary<string, string?> { ["Observability:Console:Format"] = "Ecs" });

        Assert.Contains(sink.Events, e => e.MessageTemplate.Text == "Starting {Service} {Version} in {Environment}");
    }

    [Fact]
    public async Task Default_levels_apply_when_logging_settings_do_not_name_the_category()
    {
        var sink = new CapturingSink();
        await using var app = await TestService.StartAsync(sink, new Dictionary<string, string?>
        {
            ["Logging:LogLevel:Default"] = "Information",
            ["Logging:LogLevel:Yarp"] = "Debug",
        });
        var loggers = app.Services.GetRequiredService<ILoggerFactory>();

        Assert.False(loggers.CreateLogger("Microsoft.AspNetCore.Hosting.Diagnostics").IsEnabled(LogLevel.Information));
        Assert.False(loggers.CreateLogger("Microsoft.EntityFrameworkCore.Infrastructure").IsEnabled(LogLevel.Information));
        Assert.False(loggers.CreateLogger("System.Net.Http.HttpClient.Default").IsEnabled(LogLevel.Information));
        Assert.True(loggers.CreateLogger("Microsoft.Hosting.Lifetime").IsEnabled(LogLevel.Information));
        Assert.True(loggers.CreateLogger("Sales.Application.Something").IsEnabled(LogLevel.Information));
        // Named in Logging:LogLevel: the setting wins over the default.
        Assert.True(loggers.CreateLogger("Yarp.ReverseProxy.Forwarder").IsEnabled(LogLevel.Debug));
    }

    [Fact]
    public async Task Serilog_is_the_only_logging_provider()
    {
        var sink = new CapturingSink();
        await using var app = await TestService.StartAsync(sink);

        var provider = Assert.Single(app.Services.GetServices<ILoggerProvider>());
        Assert.Equal("SerilogLoggerProvider", provider.GetType().Name);
    }

    [Theory]
    [InlineData("sales", "", "logs-company.sales-development")]
    [InlineData("web-bff", "", "logs-company.web_bff-development")]
    [InlineData("sales", "Staging-EU", "logs-company.sales-staging_eu")]
    public void Data_stream_name(string service, string configuredNamespace, string expected)
    {
        var name = PlatformLoggerFactory.DataStream(
            new ServiceInfo(service, "1.0.0", "development", "host"),
            new ElasticsearchLogOptions { Namespace = configuredNamespace });

        Assert.Equal(expected, name.ToString());
    }

    [Fact]
    public async Task Startup_and_stopped_lines_are_written_and_the_logger_is_disposed_on_shutdown()
    {
        var sink = new CapturingSink();
        var app = await TestService.StartAsync(sink);

        await app.StopAsync();
        await app.DisposeAsync();

        Assert.Contains(sink.Events, e => e.MessageTemplate.Text == "Starting {Service} {Version} in {Environment}");
        Assert.Contains(sink.Events, e => e.MessageTemplate.Text == "Stopped {Service}");
        // Disposing the logger disposes its sinks, which is what flushes the Elasticsearch buffer.
        Assert.True(sink.Disposed);
    }

    private static ObservabilityOptions Elasticsearch(Action<ElasticsearchLogOptions> configure)
    {
        var options = new ObservabilityOptions();
        options.Elasticsearch.Enabled = true;
        options.Elasticsearch.Endpoints.Add("http://localhost:9200");
        configure(options.Elasticsearch);
        return options;
    }

    private static WebApplicationBuilder Builder(Dictionary<string, string?> settings)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        builder.Configuration.AddInMemoryCollection(settings);
        return builder;
    }
}

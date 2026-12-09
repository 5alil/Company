using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace BB.Redis.Tests;

public class OptionsValidationTests
{
    private const string WithPassword = "redis-0:6379,password=secret-pw";

    [Fact]
    public void Development_without_a_section_uses_the_local_defaults()
    {
        var options = Resolve(Environments.Development, []);

        Assert.Equal("dev", options.Environment);
        Assert.Equal("localhost:6379", options.Cache.ConnectionString);
        Assert.Equal("localhost:6379", options.Coordination.ConnectionString);
    }

    [Fact]
    public void Development_accepts_a_connection_string_without_password()
    {
        var options = Resolve(Environments.Development, Settings("dev", "localhost:6379", "localhost:6380"));

        Assert.Equal("localhost:6380", options.Coordination.ConnectionString);
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void Outside_development_a_missing_section_fails(string environment)
    {
        var failure = Assert.Throws<OptionsValidationException>(() => Resolve(environment, []));

        Assert.Contains(failure.Failures, f => f.StartsWith("Redis:Environment is required", StringComparison.Ordinal));
        Assert.Contains(failure.Failures, f => f.StartsWith("Redis:Cache:ConnectionString is required", StringComparison.Ordinal));
        Assert.Contains(failure.Failures, f => f.StartsWith("Redis:Coordination:ConnectionString is required", StringComparison.Ordinal));
    }

    [Fact]
    public void Outside_development_each_connection_string_needs_a_password()
    {
        var failure = Assert.Throws<OptionsValidationException>(() =>
            Resolve(Environments.Production, Settings("prod", WithPassword, "redis-0:6379")));

        var only = Assert.Single(failure.Failures);
        Assert.Equal("Redis:Coordination:ConnectionString needs a password outside Development (password=…).", only);
    }

    [Fact]
    public void Outside_development_complete_settings_are_valid()
    {
        var sentinel = "sentinel-0:26379,sentinel-1:26379,sentinel-2:26379,serviceName=company-redis,password=secret-pw,ssl=true";

        var options = Resolve(Environments.Production, Settings("prod", WithPassword, sentinel));

        Assert.Equal("prod", options.Environment);
    }

    [Theory]
    [InlineData("Dev")]
    [InlineData("dev:x")]
    [InlineData("1dev")]
    [InlineData("dev env")]
    public void An_invalid_environment_prefix_fails_in_every_environment(string prefix)
    {
        foreach (var environment in new[] { Environments.Development, Environments.Production })
        {
            var failure = Assert.Throws<OptionsValidationException>(() =>
                Resolve(environment, Settings(prefix, WithPassword, WithPassword)));

            Assert.Contains(failure.Failures, f => f.StartsWith("Redis:Environment '", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void An_unparsable_connection_string_fails_without_echoing_it()
    {
        var failure = Assert.Throws<OptionsValidationException>(() =>
            Resolve(Environments.Development, Settings("dev", "localhost:6379,password=secret-pw,notAnOption=1", "localhost:6379")));

        var only = Assert.Single(failure.Failures);
        Assert.Equal("Redis:Cache:ConnectionString is not a valid StackExchange.Redis connection string.", only);
        Assert.DoesNotContain("secret-pw", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_service_outside_development_does_not_start_without_settings()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.WebHost.UseTestServer();
        builder.Services.AddPlatformRedis(builder.Configuration);
        await using var app = builder.Build();

        await Assert.ThrowsAsync<OptionsValidationException>(() => app.StartAsync());
    }

    private static Dictionary<string, string?> Settings(string environment, string cache, string coordination) => new()
    {
        ["Redis:Environment"] = environment,
        ["Redis:Cache:ConnectionString"] = cache,
        ["Redis:Coordination:ConnectionString"] = coordination,
    };

    private static RedisOptions Resolve(string environmentName, Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        services.AddSingleton<IHostEnvironment>(new TestEnvironment(environmentName));
        services.AddPlatformRedis(configuration);
        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<IOptions<RedisOptions>>().Value;
    }

    private sealed class TestEnvironment(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;

        public string ApplicationName { get; set; } = "BB.Redis.Tests";

        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;

        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } =
            new Microsoft.Extensions.FileProviders.NullFileProvider();
    }
}

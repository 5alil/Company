using Confluent.Kafka;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace BB.Messaging.Tests;

/// <summary>Round-2 A-04: one place builds every client's security settings, and unsafe settings stop the start.</summary>
public sealed class KafkaSecurityTests
{
    [Fact]
    public void Sasl_ssl_settings_reach_the_client_config()
    {
        var options = new KafkaOptions
        {
            BootstrapServers = "kafka-0:9093",
            ClientId = "inventory-api",
            SecurityProtocol = SecurityProtocol.SaslSsl,
            SaslMechanism = SaslMechanism.ScramSha512,
            SaslUsername = "inventory",
            SaslPassword = "secret",
            SslCaLocation = "/etc/kafka/ca.crt",
        };

        var consumer = new ConsumerConfig { GroupId = "g" }.WithPlatformSettings(options);
        var admin = new AdminClientConfig().WithPlatformSettings(options);

        foreach (ClientConfig config in new ClientConfig[] { consumer, admin })
        {
            Assert.Equal("kafka-0:9093", config.BootstrapServers);
            Assert.Equal("inventory-api", config.ClientId);
            Assert.Equal(SecurityProtocol.SaslSsl, config.SecurityProtocol);
            Assert.Equal(SaslMechanism.ScramSha512, config.SaslMechanism);
            Assert.Equal("inventory", config.SaslUsername);
            Assert.Equal("secret", config.SaslPassword);
            Assert.Equal("/etc/kafka/ca.crt", config.SslCaLocation);
            Assert.Equal(SslEndpointIdentificationAlgorithm.Https, config.SslEndpointIdentificationAlgorithm);
        }

        Assert.Equal("g", consumer.GroupId);
    }

    [Fact]
    public void Plaintext_sets_no_credentials()
    {
        var config = new ProducerConfig().WithPlatformSettings(new KafkaOptions { BootstrapServers = "localhost:9092", SaslUsername = "x", SaslPassword = "y" });

        Assert.Equal(SecurityProtocol.Plaintext, config.SecurityProtocol);
        Assert.Null(config.SaslUsername);
        Assert.Null(config.SaslPassword);
    }

    [Theory]
    [InlineData("Development", false, true)]
    [InlineData("Production", false, false)]
    [InlineData("Staging", false, false)]
    [InlineData("Production", true, true)]
    public void Plaintext_is_refused_outside_development_unless_allowed(string environment, bool allowPlaintext, bool valid)
    {
        var result = Validate(environment, new KafkaOptions { BootstrapServers = "kafka:9092", AllowPlaintext = allowPlaintext });

        Assert.Equal(valid, result.Succeeded);
        if (!valid)
        {
            Assert.Contains("AllowPlaintext", result.FailureMessage, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Sasl_without_credentials_is_refused()
    {
        var result = Validate("Production", new KafkaOptions { BootstrapServers = "kafka:9093", SecurityProtocol = SecurityProtocol.SaslSsl, SaslUsername = "u" });

        Assert.False(result.Succeeded);
        Assert.Contains("SaslPassword", result.FailureMessage, StringComparison.Ordinal);
    }

    [Fact]
    public void Sasl_ssl_with_credentials_is_valid_in_production()
    {
        var result = Validate("Production", new KafkaOptions
        {
            BootstrapServers = "kafka:9093",
            SecurityProtocol = SecurityProtocol.SaslSsl,
            SaslUsername = "u",
            SaslPassword = "p",
        });

        Assert.True(result.Succeeded, result.FailureMessage);
    }

    private static ValidateOptionsResult Validate(string environment, KafkaOptions options)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IHostEnvironment>(new Environment { EnvironmentName = environment });
        using var provider = services.BuildServiceProvider();
        return new KafkaOptionsValidator(provider).Validate(null, options);
    }

    private sealed class Environment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Production";

        public string ApplicationName { get; set; } = "test";

        public string ContentRootPath { get; set; } = "/";

        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = null!;
    }
}

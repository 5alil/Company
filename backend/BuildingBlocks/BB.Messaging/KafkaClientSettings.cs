using Confluent.Kafka;

namespace BB.Messaging;

/// <summary>
/// The one place that turns <see cref="KafkaOptions"/> into a client config (round-2 A-04). Every producer, consumer and
/// admin client of the platform is built through <see cref="WithPlatformSettings{T}"/>, so the brokers, client id and
/// security settings (TLS, SASL) are the same everywhere and a new client cannot forget them.
/// </summary>
public static class KafkaClientSettings
{
    /// <summary>Sets the brokers, the client id (unless already set) and the security settings of <paramref name="options"/>.</summary>
    public static T WithPlatformSettings<T>(this T config, KafkaOptions options)
        where T : ClientConfig
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(options);

        config.BootstrapServers = options.BootstrapServers;
        config.ClientId ??= options.ClientId;
        config.SecurityProtocol = options.SecurityProtocol;

        if (options.SecurityProtocol is SecurityProtocol.SaslSsl or SecurityProtocol.SaslPlaintext)
        {
            config.SaslMechanism = options.SaslMechanism;
            config.SaslUsername = options.SaslUsername;
            config.SaslPassword = options.SaslPassword;
        }

        if (options.SecurityProtocol is SecurityProtocol.Ssl or SecurityProtocol.SaslSsl)
        {
            SetIfPresent(options.SslCaLocation, v => config.SslCaLocation = v);
            SetIfPresent(options.SslCertificateLocation, v => config.SslCertificateLocation = v);
            SetIfPresent(options.SslKeyLocation, v => config.SslKeyLocation = v);
            SetIfPresent(options.SslKeyPassword, v => config.SslKeyPassword = v);
            // Check the broker's host name against its certificate (librdkafka's default, stated so nobody turns it off by accident).
            config.SslEndpointIdentificationAlgorithm = SslEndpointIdentificationAlgorithm.Https;
        }

        return config;
    }

    private static void SetIfPresent(string? value, Action<string> set)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            set(value);
        }
    }
}

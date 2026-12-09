using System.Text.RegularExpressions;

namespace Solution.ArchitectureTests;

/// <summary>
/// Round-2 A-04: every Kafka client (producer, consumer, admin) is built through <c>KafkaClientSettings.WithPlatformSettings</c>,
/// so the brokers and the TLS/SASL settings cannot be forgotten by a new client. Source files are found on disk.
/// </summary>
public partial class KafkaRulesTests
{
    private static readonly string BackendRoot = FindBackendRoot();

    [Fact]
    public void Kafka_clients_are_found()
    {
        Assert.Contains(ClientFiles(), file => file.EndsWith("KafkaProducer.cs", StringComparison.Ordinal));
        Assert.Contains(ClientFiles(), file => file.EndsWith("SnapshotConsumer.cs", StringComparison.Ordinal));
    }

    [Fact]
    public void Every_kafka_client_config_gets_the_platform_settings()
    {
        var offenders = ClientFiles()
            .Select(file => (File: file, Text: File.ReadAllText(file)))
            .Where(f => ClientConfig().Matches(f.Text).Count > PlatformSettings().Matches(f.Text).Count)
            .Select(f => Path.GetRelativePath(BackendRoot, f.File))
            .ToList();

        Assert.Empty(offenders);
    }

    private static IEnumerable<string> ClientFiles() =>
        Directory.EnumerateFiles(BackendRoot, "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj" or "tests" or "Tests"))
            .Where(path => ClientConfig().IsMatch(File.ReadAllText(path)));

    [GeneratedRegex(@"new (Producer|Consumer|AdminClient)Config\b")]
    private static partial Regex ClientConfig();

    [GeneratedRegex(@"\.WithPlatformSettings\(")]
    private static partial Regex PlatformSettings();

    private static string FindBackendRoot()
    {
        // A build with --artifacts-path puts the test binaries outside the source tree; this variable then names it.
        if (Environment.GetEnvironmentVariable("COMPANY_BACKEND_ROOT") is { Length: > 0 } root)
        {
            return root;
        }

        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Company.sln")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException("Company.sln not found above " + AppContext.BaseDirectory);
    }
}

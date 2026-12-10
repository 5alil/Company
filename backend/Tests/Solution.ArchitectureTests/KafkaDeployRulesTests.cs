using System.Text.Json;
using System.Text.RegularExpressions;

namespace Solution.ArchitectureTests;

/// <summary>
/// Round-3 D-01 and B-04: the Strimzi files in backend/deploy/kafka grant every consumer group a service uses and create
/// every topic it needs, so a fresh install needs no manual ACL or topic step. Source and deploy files are read from disk.
/// </summary>
public partial class KafkaDeployRulesTests
{
    private static readonly string BackendRoot = SourceTree.BackendRoot;
    private static readonly string KafkaDeploy = Path.Combine(BackendRoot, "deploy", "kafka");

    [Fact]
    public void Every_consumer_group_in_code_is_a_ClientId_prefix_or_the_configured_group()
    {
        // A group must be either Kafka:ConsumerGroupId (granted by name) or "{ClientId}-<purpose>" (granted by the
        // user's prefix ACL). Any other form would need its own ACL, which this test cannot see.
        var offenders = SourceFiles()
            .SelectMany(file => GroupIdAssignment().Matches(File.ReadAllText(file))
                .Select(m => (File: Path.GetRelativePath(BackendRoot, file), Value: m.Groups["value"].Value.Trim())))
            .Where(g => !ClientIdPrefixGroup().IsMatch(g.Value) && !g.Value.EndsWith("ConsumerGroupId", StringComparison.Ordinal)
                && g.Value != "groupId")
            .Select(g => $"{g.File}: GroupId = {g.Value}")
            .ToList();

        Assert.Empty(offenders);
    }

    [Fact]
    public void Every_service_user_may_use_its_own_groups()
    {
        var users = KafkaUsers();
        var problems = new List<string>();

        foreach (var service in ServiceKafkaSettings())
        {
            if (!users.TryGetValue(service.ClientId, out var acls))
            {
                problems.Add($"{service.Project}: no KafkaUser '{service.ClientId}'");
                continue;
            }

            // Every "{ClientId}-..." group (permission cache, realtime topics, any new one).
            if (!acls.Any(a => a is { Type: "group", PatternType: "prefix" } && a.Name == service.ClientId + "-" && a.Allows("Read")))
            {
                problems.Add($"{service.ClientId}: no prefix group ACL '{service.ClientId}-' with Read");
            }

            if (service.ConsumerGroupId is { } group && !acls.Any(a => a.Type == "group" && a.Covers(group) && a.Allows("Read")))
            {
                problems.Add($"{service.ClientId}: consumer group '{group}' is not granted");
            }
        }

        Assert.Empty(problems);
    }

    [Fact]
    public void Every_topic_in_code_is_a_KafkaTopic_with_its_dead_letter_twin_where_an_inbox_reads_it()
    {
        var topics = KafkaTopics();
        var inCode = TopicsInCode();
        Assert.NotEmpty(inCode);

        var missing = inCode.Where(t => !topics.ContainsKey(t)).ToList();
        Assert.Empty(missing);

        // Every topic in the local compose stack's dead-letter loop needs its twin in production too.
        var dlqMissing = ComposeDeadLetterSources().Where(t => !topics.ContainsKey(t + ".dlq")).ToList();
        Assert.Empty(dlqMissing);
    }

    [Fact]
    public void Topics_have_production_replication_and_match_the_local_partitions()
    {
        var topics = KafkaTopics();
        var compose = ComposePartitions();
        var problems = new List<string>();

        foreach (var (name, topic) in topics)
        {
            if (topic.Replicas < 3 || topic.MinInsyncReplicas != 2)
            {
                problems.Add($"{name}: replicas {topic.Replicas}, min.insync.replicas {topic.MinInsyncReplicas}");
            }

            if (compose.TryGetValue(name, out var local) && local != topic.Partitions)
            {
                problems.Add($"{name}: {topic.Partitions} partitions here, {local} in docker-compose.kafka.yml");
            }
        }

        Assert.Empty(problems);
    }

    // ---- sources -------------------------------------------------------------------------------------------------

    private static IEnumerable<string> SourceFiles() =>
        Directory.EnumerateFiles(BackendRoot, "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj" or "tests" or "Tests"));

    private static List<string> TopicsInCode() =>
        SourceFiles()
            .Where(path => path.Contains(".Contracts", StringComparison.Ordinal))
            .SelectMany(file => TopicConstant().Matches(File.ReadAllText(file)).Select(m => m.Groups["topic"].Value))
            .Distinct()
            .ToList();

    private sealed record ServiceKafka(string Project, string ClientId, string? ConsumerGroupId);

    private static List<ServiceKafka> ServiceKafkaSettings()
    {
        var result = new List<ServiceKafka>();
        foreach (var file in Directory.EnumerateFiles(BackendRoot, "appsettings.json", SearchOption.AllDirectories)
                     .Where(path => !path.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj" or "tests" or "Tests")))
        {
            using var json = JsonDocument.Parse(File.ReadAllText(file), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            if (!json.RootElement.TryGetProperty("Kafka", out var kafka) || !kafka.TryGetProperty("ClientId", out var clientId))
            {
                continue;
            }

            var group = kafka.TryGetProperty("ConsumerGroupId", out var g) ? g.GetString() : null;
            result.Add(new ServiceKafka(Path.GetRelativePath(BackendRoot, file), clientId.GetString()!, group));
        }

        Assert.NotEmpty(result);
        return result;
    }

    private static List<string> ComposeDeadLetterSources()
    {
        var text = File.ReadAllText(Path.Combine(BackendRoot, "docker-compose.kafka.yml"));
        var loop = DeadLetterLoop().Match(text);
        Assert.True(loop.Success, "The dead-letter loop in docker-compose.kafka.yml was not found");
        return [.. loop.Groups["topics"].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries)];
    }

    private static Dictionary<string, int> ComposePartitions() =>
        ComposeTopic().Matches(File.ReadAllText(Path.Combine(BackendRoot, "docker-compose.kafka.yml")))
            .ToDictionary(m => m.Groups["topic"].Value, m => int.Parse(m.Groups["partitions"].Value, System.Globalization.CultureInfo.InvariantCulture));

    // ---- Strimzi files (a small reader for their fixed shape, so the test needs no YAML library) -----------------

    private sealed record Acl(string Type, string Name, string PatternType, string[] Operations)
    {
        public bool Covers(string resource) => PatternType == "prefix" ? resource.StartsWith(Name, StringComparison.Ordinal) : resource == Name;

        public bool Allows(string operation) => Operations.Contains(operation) || Operations.Contains("All");
    }

    private sealed record Topic(int Partitions, int Replicas, int? MinInsyncReplicas);

    private static IEnumerable<string> Documents(string file) =>
        Regex.Split(File.ReadAllText(Path.Combine(KafkaDeploy, file)).Replace("\r\n", "\n", StringComparison.Ordinal), @"^---\s*$", RegexOptions.Multiline);

    private static Dictionary<string, List<Acl>> KafkaUsers() =>
        Documents("kafka-users.yaml")
            .Where(doc => doc.Contains("kind: KafkaUser", StringComparison.Ordinal))
            .ToDictionary(
                doc => MetadataName().Match(doc).Groups["name"].Value,
                doc => AclBlock().Matches(doc)
                    .Select(m => new Acl(
                        m.Groups["type"].Value,
                        m.Groups["name"].Value,
                        m.Groups["pattern"].Value,
                        m.Groups["ops"].Value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)))
                    .ToList());

    private static Dictionary<string, Topic> KafkaTopics() =>
        Documents("kafka-topics.yaml")
            .Where(doc => doc.Contains("kind: KafkaTopic", StringComparison.Ordinal))
            .ToDictionary(
                doc => MetadataName().Match(doc).Groups["name"].Value,
                doc => new Topic(
                    IntValue(doc, "partitions") ?? 0,
                    IntValue(doc, "replicas") ?? 0,
                    IntValue(doc, "min.insync.replicas")));

    private static int? IntValue(string doc, string key)
    {
        var match = Regex.Match(doc, @"^\s+" + Regex.Escape(key) + @":\s*(\d+)\s*$", RegexOptions.Multiline);
        return match.Success ? int.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) : null;
    }

    [GeneratedRegex(@"GroupId\s*=\s*(?<value>[^,\r\n]+),")]
    private static partial Regex GroupIdAssignment();

    [GeneratedRegex(@"^\$""\{[\w.]*ClientId\}-[a-z0-9-]+""$")]
    private static partial Regex ClientIdPrefixGroup();

    [GeneratedRegex(@"const string \w+ = ""(?<topic>[a-z0-9-]+\.[a-z0-9.-]+\.v\d+)""")]
    private static partial Regex TopicConstant();

    [GeneratedRegex(@"for topic in (?<topics>[a-z0-9.\- ]+); do")]
    private static partial Regex DeadLetterLoop();

    [GeneratedRegex(@"--topic (?<topic>[a-z0-9.-]+) --partitions (?<partitions>\d+)")]
    private static partial Regex ComposeTopic();

    [GeneratedRegex(@"^metadata:\s*\n\s+name:\s*(?<name>\S+)", RegexOptions.Multiline)]
    private static partial Regex MetadataName();

    [GeneratedRegex(@"- resource:\s*\n\s+type:\s*(?<type>\w+)\s*\n\s+name:\s*(?<name>\S+)\s*\n\s+patternType:\s*(?<pattern>\w+)\s*\n\s+operations:\s*\[(?<ops>[^\]]*)\]")]
    private static partial Regex AclBlock();
}

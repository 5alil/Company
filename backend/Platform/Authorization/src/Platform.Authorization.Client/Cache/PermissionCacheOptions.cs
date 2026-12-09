namespace Platform.Authorization.Client.Cache;

/// <summary>Settings of the "PermissionCache" section: when a pod's permissions count as stale (round-2 A-06).</summary>
public sealed class PermissionCacheOptions
{
    public const string SectionName = "PermissionCache";

    /// <summary>
    /// A pod whose snapshot consumer has not been confirmed at the end of every partition for this long leaves the load
    /// balancer (readiness 503): it may be enforcing permissions that were revoked meanwhile. Kafka must stay unreachable
    /// this long before every pod goes unready together, so it is a trade between revocation speed and riding out an
    /// outage. Zero turns the check off.
    /// </summary>
    public TimeSpan StaleAfter { get; set; } = TimeSpan.FromMinutes(2);

    /// <summary>How often the consumer compares its position with the end of each partition.</summary>
    public TimeSpan CheckInterval { get; set; } = TimeSpan.FromSeconds(15);
}

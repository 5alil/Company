namespace BB.Infrastructure.Persistence;

/// <summary>
/// Settings of the "Database" configuration section: the connection pool and timeouts of a service's database
/// (round-2 assessment A-05). Every pod of every service opens its own pool on the one Oracle instance, so the pool size
/// is a budget: services × pods × <see cref="MaxPoolSize"/> must stay below the instance's session limit.
/// </summary>
public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    /// <summary>
    /// Most open connections of one pod (<c>Max Pool Size</c>). The driver default is 100, which is 1,500 sessions for
    /// 5 services × 3 pods. Used only when the connection string does not set <c>Max Pool Size</c> itself.
    /// </summary>
    public int MaxPoolSize { get; set; } = 20;

    /// <summary>Longest wait for a free pooled connection or a new one (<c>Connection Timeout</c>). Used only when the connection string does not set it.</summary>
    public TimeSpan ConnectionTimeout { get; set; } = TimeSpan.FromSeconds(15);

    /// <summary>Longest run of one SQL command before it is cancelled. The driver default is no limit.</summary>
    public TimeSpan CommandTimeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>Longest wait of the readiness check for a connection.</summary>
    public TimeSpan ReadinessTimeout { get; set; } = TimeSpan.FromSeconds(3);
}

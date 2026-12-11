using BB.Domain;

namespace Integration.Domain.Partners;

/// <summary>
/// An external system that calls us through Integration.Gateway (docs/INTEGRATION-PLAN.md §9 <c>INT_PARTNERS</c>), bound to
/// a connector whose inbound handlers map its messages. Phase I2 creates the table; management and use come with I5.
/// </summary>
public sealed class Partner : AggregateRoot<string>, IVersioned
{
    private Partner(string id, string name, string connectorId, DateTime nowUtc, string changedBy)
        : base(id)
    {
        Name = name;
        ConnectorId = connectorId;
        AllowedEvents = [];
        AllowedQueries = [];
        IpAllowList = [];
        CreatedAtUtc = nowUtc;
        ChangedAtUtc = nowUtc;
        ChangedBy = changedBy;
    }

    public string Name { get; private set; }

    public string ConnectorId { get; private init; }

    public bool Enabled { get; private set; }

    public List<string> AllowedEvents { get; private set; }

    public List<string> AllowedQueries { get; private set; }

    /// <summary>CIDR ranges; empty: any address.</summary>
    public List<string> IpAllowList { get; private set; }

    /// <summary>Requests per minute per Gateway pod; 0: the Gateway's default.</summary>
    public int RateLimitPerMinute { get; private set; }

    public long Version { get; private set; } = 1;

    public DateTime CreatedAtUtc { get; private init; }

    public DateTime ChangedAtUtc { get; private set; }

    public string ChangedBy { get; private set; }

    /// <summary>A new partner starts disabled, with nothing allowed.</summary>
    public static Partner Create(string id, string name, string connectorId, DateTime nowUtc, string changedBy) =>
        new(id, name, connectorId, nowUtc, changedBy);

#pragma warning disable CS8618 // Used by EF Core only.
    private Partner()
        : base(default!)
    {
    }
#pragma warning restore CS8618
}

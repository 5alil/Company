using System.Collections.Concurrent;

namespace MockPartner;

/// <summary>How the mock answers every call (<c>PUT /admin/mode</c>), for resilience tests.</summary>
internal enum PartnerMode
{
    /// <summary>Answers by the test numbers.</summary>
    Normal,

    /// <summary>Every vendor call answers 503.</summary>
    All503,

    /// <summary>Every vendor call waits <see cref="MockPartnerOptions.SlowDelay"/> first.</summary>
    Slow,
}

/// <summary>The mock's memory: its mode, request counters (<c>GET /admin/stats</c>) and the CRM records.</summary>
internal sealed class MockPartnerState
{
    private readonly ConcurrentDictionary<string, long> _counters = new(StringComparer.Ordinal);

    public PartnerMode Mode { get; set; } = PartnerMode.Normal;

    public ConcurrentDictionary<string, CrmRecord> Customers { get; } = new(StringComparer.Ordinal);

    public void Count(string name) => _counters.AddOrUpdate(name, 1, (_, value) => value + 1);

    public IReadOnlyDictionary<string, long> Counters => new SortedDictionary<string, long>(_counters, StringComparer.Ordinal);

    public void Reset()
    {
        Mode = PartnerMode.Normal;
        _counters.Clear();
        Customers.Clear();
    }
}

internal sealed record CrmRecord(string CrmCustomerId, string Name, string Email, string? TaxNumber, int Upserts);

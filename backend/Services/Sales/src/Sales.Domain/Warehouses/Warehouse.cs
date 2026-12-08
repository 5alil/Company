using BB.Domain;

namespace Sales.Domain.Warehouses;

/// <summary>
/// Sales' local, read-only copy of an Inventory warehouse (a replica in the SALES schema). Inventory owns warehouses;
/// Sales never edits them, it only follows Inventory's Kafka events. That lets a customer pick a default warehouse
/// without Sales calling Inventory at request time (and keeps working when Inventory is down).
/// </summary>
public sealed class Warehouse : AggregateRoot<WarehouseId>
{
    private Warehouse(WarehouseId id, string code, string name, string location, DateTime lastEventAtUtc, DateTime syncedAtUtc)
        : base(id)
    {
        Code = code;
        Name = name;
        Location = location;
        IsActive = true;
        LastEventAtUtc = lastEventAtUtc;
        SyncedAtUtc = syncedAtUtc;
    }

    public string Code { get; private set; }

    public string Name { get; private set; }

    public string Location { get; private set; }

    /// <summary>False once Inventory deleted the warehouse. Kept (not removed) so existing customers still show its name.</summary>
    public bool IsActive { get; private set; }

    /// <summary>When the last applied event happened in Inventory. Older events arriving late are ignored.</summary>
    public DateTime LastEventAtUtc { get; private set; }

    /// <summary>When Sales last changed this copy.</summary>
    public DateTime SyncedAtUtc { get; private set; }

    /// <summary>First event Sales sees for this warehouse.</summary>
    public static Warehouse FromInventory(WarehouseId id, string code, string name, string location, DateTime occurredAtUtc, DateTime nowUtc) =>
        new(id, code, name, location, occurredAtUtc, nowUtc);

    /// <summary>Applies Inventory's current state (created/updated). Returns false if the event is older than what we have.</summary>
    public bool ApplyChange(string code, string name, string location, DateTime occurredAtUtc, DateTime nowUtc)
    {
        if (occurredAtUtc < LastEventAtUtc)
        {
            return false;
        }

        (Code, Name, Location) = (code, name, location);
        IsActive = true;
        LastEventAtUtc = occurredAtUtc;
        SyncedAtUtc = nowUtc;
        return true;
    }

    /// <summary>Inventory deleted the warehouse. Returns false if the event is older than what we have.</summary>
    public bool MarkRemoved(DateTime occurredAtUtc, DateTime nowUtc)
    {
        if (occurredAtUtc < LastEventAtUtc)
        {
            return false;
        }

        IsActive = false;
        LastEventAtUtc = occurredAtUtc;
        SyncedAtUtc = nowUtc;
        return true;
    }

#pragma warning disable CS8618 // Used by EF Core only.
    private Warehouse()
        : base(default)
    {
    }
#pragma warning restore CS8618
}

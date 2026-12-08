using AuthZ.Contracts.Events;
using Platform.Authorization.Client.Cache;

namespace Platform.Authorization.Client.Tests;

public class PermissionCacheTests
{
    private static readonly Guid Ahmed = Guid.NewGuid();

    private static EffectivePermissionsSnapshot Snapshot(long version, params string[] permissions) =>
        new(Ahmed, permissions, version, DateTime.UtcNow);

    [Fact]
    public void A_newer_snapshot_replaces_the_older_one()
    {
        var cache = new PermissionCache();

        Assert.True(cache.Apply(Snapshot(1, "Sales.Customers.View")));
        Assert.True(cache.Apply(Snapshot(2, "Inventory.Warehouses.Manage")));

        Assert.Equal(["Inventory.Warehouses.Manage"], cache.Get(Ahmed)!);
        Assert.Equal(2, cache.GetVersion(Ahmed));
    }

    [Fact]
    public void An_older_snapshot_arriving_late_is_ignored()
    {
        var cache = new PermissionCache();
        cache.Apply(Snapshot(3, "Sales.Customers.View"));

        Assert.False(cache.Apply(Snapshot(2, "Sales.Customers.Manage")));
        Assert.Equal(["Sales.Customers.View"], cache.Get(Ahmed)!);
    }

    [Fact]
    public void Nothing_is_granted_before_the_topic_was_read()
    {
        var cache = new PermissionCache();
        cache.Apply(Snapshot(1, "Sales.Customers.View"));

        Assert.False(cache.IsReady);
        Assert.Empty(cache.GetOrEmpty(Ahmed));

        cache.MarkReady();
        Assert.Equal(["Sales.Customers.View"], cache.GetOrEmpty(Ahmed));
    }

    [Fact]
    public void Unknown_and_removed_users_have_no_permissions()
    {
        var cache = new PermissionCache();
        cache.MarkReady();
        cache.Apply(Snapshot(1, "Sales.Customers.View"));

        cache.Remove(Ahmed);

        Assert.Empty(cache.GetOrEmpty(Ahmed));
        Assert.Empty(cache.GetOrEmpty(Guid.NewGuid()));
        Assert.Equal(0, cache.Count);
    }

    [Fact]
    public void Permission_codes_are_case_sensitive()
    {
        var cache = new PermissionCache();
        cache.MarkReady();
        cache.Apply(Snapshot(1, "Sales.Customers.View"));

        Assert.DoesNotContain("sales.customers.view", cache.GetOrEmpty(Ahmed));
    }
}

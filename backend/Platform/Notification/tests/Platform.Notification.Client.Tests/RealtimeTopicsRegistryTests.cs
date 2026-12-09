using Platform.Notification.Client.Topics;

namespace Platform.Notification.Client.Tests;

public sealed class RealtimeTopicsRegistryTests
{
    private const string View = "Inventory.Warehouses.View";
    private const string Manage = "Inventory.Warehouses.Manage";

    [Fact]
    public void A_topic_of_the_service_with_permissions_is_declared()
    {
        var registry = new RealtimeTopicsRegistry("inventory").Topic("inventory.warehouses", View, Manage);

        var topic = Assert.Single(registry.Topics);
        Assert.Equal("inventory.warehouses", topic.Topic);
        Assert.Equal([View, Manage], topic.Permissions);
        Assert.True(registry.IsDeclared("inventory.warehouses"));
        Assert.False(registry.IsDeclared("inventory.items"));
    }

    [Theory]
    [InlineData("sales.warehouses")]
    [InlineData("inventory")]
    [InlineData("Inventory.Warehouses")]
    [InlineData("inventory.ware houses")]
    [InlineData("inventory.warehouses.extra")]
    public void A_topic_that_is_not_service_dot_entities_in_lower_case_is_rejected(string topic) =>
        Assert.Throws<ArgumentException>(() => new RealtimeTopicsRegistry("inventory").Topic(topic, View));

    [Theory]
    [InlineData("Inventory")]
    [InlineData("in ventory")]
    [InlineData("")]
    [InlineData("inventory.api")]
    public void An_invalid_service_name_is_rejected(string service) =>
        Assert.Throws<ArgumentException>(() => new RealtimeTopicsRegistry(service));

    [Fact]
    public void A_topic_without_a_permission_or_with_a_blank_one_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => new RealtimeTopicsRegistry("inventory").Topic("inventory.warehouses"));
        Assert.Throws<ArgumentException>(() => new RealtimeTopicsRegistry("inventory").Topic("inventory.warehouses", View, " "));
    }

    [Fact]
    public void A_topic_declared_twice_is_rejected() =>
        Assert.Throws<ArgumentException>(() => new RealtimeTopicsRegistry("inventory")
            .Topic("inventory.warehouses", View)
            .Topic("inventory.warehouses", Manage));

    [Fact]
    public void The_manifest_is_sorted_and_its_version_depends_only_on_the_content()
    {
        var a = new RealtimeTopicsRegistry("inventory").Topic("inventory.warehouses", Manage, View).Topic("inventory.items", View);
        var b = new RealtimeTopicsRegistry("inventory").Topic("inventory.items", View).Topic("inventory.warehouses", View, Manage);
        var c = new RealtimeTopicsRegistry("inventory").Topic("inventory.items", View).Topic("inventory.warehouses", View);

        var manifest = a.BuildManifest(new DateTime(2026, 12, 9, 0, 0, 0, DateTimeKind.Utc));

        Assert.Equal("inventory", manifest.Service);
        Assert.Equal(["inventory.items", "inventory.warehouses"], manifest.Topics.Select(t => t.Topic));
        Assert.Equal([Manage, View], manifest.Topics[1].Permissions);
        Assert.Equal(manifest.Version, b.BuildManifest(DateTime.UtcNow).Version);
        Assert.NotEqual(manifest.Version, c.BuildManifest(DateTime.UtcNow).Version);
    }
}

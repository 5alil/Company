using Platform.Authorization.Client.Manifest;

namespace Platform.Authorization.Client.Tests;

public class PermissionsRegistryTests
{
    private static readonly DateTime T0 = new(2026, 12, 8, 9, 0, 0, DateTimeKind.Utc);

    private static PermissionsRegistry Sales() => new PermissionsRegistry()
        .ForService("Sales")
        .Add("Sales.Customers.View", "View customers", "عرض العملاء")
        .Add("Sales.Customers.Manage", "Manage customers", "إدارة العملاء", "Create and change", "إنشاء وتعديل");

    [Fact]
    public void The_manifest_lists_the_declared_permissions_in_code_order()
    {
        var manifest = Sales().BuildManifest(T0);

        Assert.Equal("Sales", manifest.Service);
        Assert.Equal(["Sales.Customers.Manage", "Sales.Customers.View"], manifest.Permissions.Select(p => p.Code));
        Assert.Equal("عرض العملاء", manifest.Permissions[1].DisplayNameAr);
        Assert.Equal(T0, manifest.PublishedAtUtc);
    }

    [Fact]
    public void The_version_depends_on_the_content_only()
    {
        var first = Sales().BuildManifest(T0).Version;
        var again = Sales().BuildManifest(T0.AddDays(1)).Version;
        var renamed = new PermissionsRegistry().ForService("Sales")
            .Add("Sales.Customers.View", "See customers", "عرض العملاء")
            .Add("Sales.Customers.Manage", "Manage customers", "إدارة العملاء", "Create and change", "إنشاء وتعديل")
            .BuildManifest(T0).Version;

        Assert.Equal(16, first.Length);
        Assert.Equal(first, again);
        Assert.NotEqual(first, renamed);
    }

    [Theory]
    [InlineData("Inventory.Warehouses.View")]
    [InlineData("Sales.Customers")]
    [InlineData("Sales.Customers.View.All")]
    public void Codes_must_be_of_the_service_and_have_three_parts(string code) =>
        Assert.Throws<ArgumentException>(() => new PermissionsRegistry().ForService("Sales").Add(code, "en", "ar"));

    [Fact]
    public void A_code_cannot_be_declared_twice() =>
        Assert.Throws<ArgumentException>(() => Sales().Add("Sales.Customers.View", "Again", "مرة أخرى"));

    [Theory]
    [InlineData("", "عرض")]
    [InlineData("View", " ")]
    public void Both_display_names_are_required(string en, string ar) =>
        Assert.Throws<ArgumentException>(() => new PermissionsRegistry().ForService("Sales").Add("Sales.Customers.View", en, ar));

    [Fact]
    public void The_service_comes_first() =>
        Assert.Throws<InvalidOperationException>(() => new PermissionsRegistry().Add("Sales.Customers.View", "View", "عرض"));

    [Fact]
    public void IsDeclared_knows_the_declared_codes()
    {
        Assert.True(Sales().IsDeclared("Sales.Customers.View"));
        Assert.False(Sales().IsDeclared("Sales.Orders.View"));
    }
}

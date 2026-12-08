using AuthZ.Domain.PermissionCatalog;
using Catalog = AuthZ.Domain.PermissionCatalog.PermissionCatalog;

namespace AuthZ.Domain.Tests.PermissionCatalog;

public class PermissionCatalogTests
{
    private static readonly DateTime T0 = new(2026, 12, 8, 9, 0, 0, DateTimeKind.Utc);

    private static PermissionDeclaration View => new("Sales.Customers.View", "View customers", "عرض العملاء");

    private static PermissionDeclaration Manage => new("Sales.Customers.Manage", "Manage customers", "إدارة العملاء");

    private static Catalog NewCatalog() => Catalog.Create("Sales").Value;

    [Theory]
    [InlineData("Sales")]
    [InlineData("Inventory")]
    public void A_catalog_belongs_to_one_service(string service) =>
        Assert.Equal(service, Catalog.Create(service).Value.Service);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("sales")]
    [InlineData("Sales.Api")]
    public void The_service_name_is_one_pascal_case_word(string? service) =>
        Assert.True(Catalog.Create(service).IsFailure);

    [Fact]
    public void The_first_manifest_adds_its_permissions()
    {
        var catalog = NewCatalog();

        var outcome = catalog.ApplyManifest("v1", T0, [View, Manage], T0);

        Assert.Equal(ManifestOutcome.Applied, outcome.Value);
        Assert.Equal(["Sales.Customers.Manage", "Sales.Customers.View"], catalog.Permissions.Select(p => p.Code).Order());
        Assert.All(catalog.Permissions, p => Assert.False(p.IsDeprecated));
        Assert.Equal("عرض العملاء", catalog.Permissions.Single(p => p.Code == View.Code).DisplayNameAr);
        Assert.Equal("v1", catalog.ManifestVersion);
    }

    [Fact]
    public void A_permission_the_manifest_no_longer_lists_is_deprecated_not_deleted()
    {
        var catalog = NewCatalog();
        catalog.ApplyManifest("v1", T0, [View, Manage], T0);

        catalog.ApplyManifest("v2", T0.AddHours(1), [View], T0.AddHours(1));

        var manage = catalog.Permissions.Single(p => p.Code == Manage.Code);
        Assert.True(manage.IsDeprecated);
        Assert.Equal(T0.AddHours(1), manage.DeprecatedAtUtc);
        Assert.False(catalog.Permissions.Single(p => p.Code == View.Code).IsDeprecated);
    }

    [Fact]
    public void A_deprecated_permission_declared_again_is_active_again_with_the_new_names()
    {
        var catalog = NewCatalog();
        catalog.ApplyManifest("v1", T0, [View, Manage], T0);
        catalog.ApplyManifest("v2", T0.AddHours(1), [View], T0.AddHours(1));

        catalog.ApplyManifest("v3", T0.AddHours(2), [View, Manage with { DisplayNameEn = "Edit customers" }], T0.AddHours(2));

        var manage = catalog.Permissions.Single(p => p.Code == Manage.Code);
        Assert.False(manage.IsDeprecated);
        Assert.Null(manage.DeprecatedAtUtc);
        Assert.Equal("Edit customers", manage.DisplayNameEn);
        Assert.Equal("v3", manage.LastSeenVersion);
    }

    [Fact]
    public void The_same_version_again_changes_nothing()
    {
        var catalog = NewCatalog();
        catalog.ApplyManifest("v1", T0, [View, Manage], T0);

        var outcome = catalog.ApplyManifest("v1", T0.AddMinutes(5), [View, Manage], T0.AddMinutes(5));

        Assert.Equal(ManifestOutcome.Unchanged, outcome.Value);
        Assert.Equal(T0.AddMinutes(5), catalog.LastManifestReceivedAtUtc);
    }

    [Fact]
    public void An_older_manifest_than_the_one_applied_is_ignored()
    {
        var catalog = NewCatalog();
        catalog.ApplyManifest("v2", T0.AddHours(1), [View], T0.AddHours(1));

        var outcome = catalog.ApplyManifest("v1", T0, [View, Manage], T0.AddHours(2));

        Assert.Equal(ManifestOutcome.Stale, outcome.Value);
        Assert.Single(catalog.Permissions);
        Assert.Equal("v2", catalog.ManifestVersion);
    }

    [Fact]
    public void A_service_cannot_declare_permissions_of_another_module()
    {
        var catalog = NewCatalog();

        var outcome = catalog.ApplyManifest("v1", T0, [View, new("Inventory.Warehouses.View", "View", "عرض")], T0);

        Assert.True(outcome.IsFailure);
        Assert.Empty(catalog.Permissions);
    }

    [Fact]
    public void An_invalid_manifest_applies_nothing()
    {
        var catalog = NewCatalog();
        catalog.ApplyManifest("v1", T0, [View], T0);

        var outcome = catalog.ApplyManifest("v2", T0.AddHours(1), [Manage, Manage, new("Sales.Bad", "x", "x"), View with { DisplayNameAr = " " }], T0.AddHours(1));

        Assert.True(outcome.IsFailure);
        Assert.Equal(3, outcome.Errors.Count);
        Assert.Equal("v1", catalog.ManifestVersion);
        Assert.Single(catalog.Permissions);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public void A_manifest_needs_a_version(string? version) =>
        Assert.True(NewCatalog().ApplyManifest(version, T0, [View], T0).IsFailure);
}

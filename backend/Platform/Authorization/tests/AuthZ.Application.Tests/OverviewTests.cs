using AuthZ.Application.Features.Overview.Queries.GetOverview;
using AuthZ.Application.Features.PermissionCatalog;

namespace AuthZ.Application.Tests;

public class OverviewTests
{
    private readonly Fakes _f = new Fakes().WithBusinessCatalog();

    private GetOverviewQueryHandler Handler(params string[] expected) =>
        new(_f.Catalogs, _f.Roles, _f.Users, new CatalogSettings { ExpectedServices = [.. expected] });

    [Fact]
    public async Task Counts_users_roles_and_services()
    {
        var viewer = _f.AddRole("Viewer", "Sales.Customers.View");
        _f.AddRole("Manager", "Inventory.Warehouses.Manage");
        _f.AddUser("admin", viewer);
        _f.AddUser("ahmed");

        var overview = await Handler().Handle(new GetOverviewQuery(), default);

        Assert.Equal(2, overview.UserCount);
        Assert.Equal(2, overview.RoleCount);
        Assert.Equal(2, overview.ServiceCount);
    }

    [Fact]
    public async Task Lists_the_first_users_with_no_role_and_counts_them_all()
    {
        var viewer = _f.AddRole("Viewer", "Sales.Customers.View");
        _f.AddUser("admin", viewer);
        _f.AddUser("sara");
        _f.AddUser("ahmed");
        _f.AddUser("mona");

        var overview = await Handler().Handle(new GetOverviewQuery(WaitingUsers: 2), default);

        Assert.Equal(3, overview.UsersWithoutRoleCount);
        Assert.Equal(["ahmed", "mona"], overview.UsersWithoutRole.Select(u => u.UserName));
    }

    [Fact]
    public async Task Services_carry_their_permission_counts_and_last_manifest_time()
    {
        var overview = await Handler().Handle(new GetOverviewQuery(), default);

        Assert.Equal(["Inventory", "Sales"], overview.Services.Select(s => s.Service));
        var sales = overview.Services[1];
        Assert.Equal(2, sales.PermissionCount);
        Assert.Equal(1, sales.DeprecatedCount); // Sales.Customers.Export left the second manifest
        Assert.Equal(Fakes.T0.AddMinutes(1), sales.LastManifestReceivedAtUtc);
    }

    [Fact]
    public async Task Expected_services_without_a_manifest_are_missing()
    {
        var overview = await Handler("Authorization", "sales", "Inventory", "Payments", " ", "payments").Handle(new GetOverviewQuery(), default);

        Assert.Equal(["Authorization", "Payments"], overview.MissingServices);
    }

    [Fact]
    public async Task Nothing_is_missing_when_no_service_is_expected()
    {
        var overview = await Handler().Handle(new GetOverviewQuery(), default);

        Assert.Empty(overview.MissingServices);
        Assert.Equal(0, overview.UsersWithoutRoleCount);
        Assert.Empty(overview.UsersWithoutRole);
    }
}

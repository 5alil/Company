using AuthZ.Domain.Roles;
using AuthZ.Domain.Services;
using AuthZ.Domain.UserAccess;
using AuthZ.Domain.UserAccess.Events;
using UserAccessAggregate = AuthZ.Domain.UserAccess.UserAccess;

namespace AuthZ.Domain.Tests.UserAccess;

public class UserAccessTests
{
    private static readonly DateTime T0 = new(2026, 12, 8, 9, 0, 0, DateTimeKind.Utc);

    private static UserAccessAggregate NewUser() =>
        UserAccessAggregate.Register(new UserId(Guid.NewGuid()), "ahmed", "ahmed@company.local", "Ahmed", isExternal: false, T0);

    [Fact]
    public void A_registered_user_is_active_with_no_roles()
    {
        var user = NewUser();

        Assert.True(user.IsActive);
        Assert.Empty(user.Roles);
        Assert.Equal(0, user.PermissionsVersion);
    }

    [Fact]
    public void Assigning_a_role_twice_changes_nothing()
    {
        var user = NewUser();
        var role = RoleId.New();
        var admin = Guid.NewGuid();

        Assert.True(user.AssignRole(role, admin, T0));
        Assert.False(user.AssignRole(role, admin, T0));

        var assignment = Assert.Single(user.Roles);
        Assert.Equal(admin, assignment.AssignedBy);
        Assert.Single(user.DomainEvents.OfType<RoleAssignedToUser>());
    }

    [Fact]
    public void Removing_a_role_the_user_does_not_have_changes_nothing()
    {
        var user = NewUser();
        var role = RoleId.New();
        user.AssignRole(role, null, T0);

        Assert.True(user.RemoveRole(role));
        Assert.False(user.RemoveRole(role));
        Assert.Empty(user.Roles);
    }

    [Fact]
    public void Deactivation_and_reactivation_ignore_events_older_than_the_last_one()
    {
        var user = NewUser();

        Assert.True(user.Deactivate(T0.AddMinutes(10)));
        Assert.False(user.Reactivate(T0.AddMinutes(5)));
        Assert.False(user.IsActive);
        Assert.True(user.Reactivate(T0.AddMinutes(20)));
        Assert.True(user.IsActive);
    }

    [Fact]
    public void An_older_profile_update_is_ignored()
    {
        var user = NewUser();
        user.UpdateProfile("ahmed", "new@company.local", "Ahmed A.", T0.AddMinutes(10));

        Assert.False(user.UpdateProfile("ahmed", "old@company.local", "Old", T0.AddMinutes(5)));
        Assert.Equal("new@company.local", user.Email);
    }

    [Fact]
    public void Every_recorded_set_of_permissions_gets_the_next_version()
    {
        var user = NewUser();

        Assert.Equal(1, user.RecordEffectivePermissions(["Sales.Customers.View"]));
        Assert.Equal(2, user.RecordEffectivePermissions([]));
        var last = user.DomainEvents.OfType<UserPermissionsChanged>().Last();
        Assert.Equal(2, last.Version);
        Assert.Empty(last.Permissions);
    }

    [Fact]
    public void Effective_permissions_are_the_union_of_the_users_roles_only()
    {
        var user = NewUser();
        var viewer = Role.Create("Viewer", null, ["Sales.Customers.View", "Inventory.Warehouses.View"], T0).Value;
        var manager = Role.Create("Manager", null, ["Inventory.Warehouses.Manage", "Inventory.Warehouses.View"], T0).Value;
        var other = Role.Create("Other", null, ["Identity.Users.Manage"], T0).Value;
        user.AssignRole(viewer.Id, null, T0);
        user.AssignRole(manager.Id, null, T0);

        var permissions = EffectivePermissionsCalculator.Calculate(user, [viewer, manager, other]);
        var sources = EffectivePermissionsCalculator.CalculateWithSources(user, [viewer, manager, other]);

        Assert.Equal(["Inventory.Warehouses.Manage", "Inventory.Warehouses.View", "Sales.Customers.View"], permissions);
        Assert.Equal(["Manager", "Viewer"], sources["Inventory.Warehouses.View"].Select(r => r.Name));
    }

    [Fact]
    public void A_deactivated_user_has_no_effective_permissions()
    {
        var user = NewUser();
        var viewer = Role.Create("Viewer", null, ["Sales.Customers.View"], T0).Value;
        user.AssignRole(viewer.Id, null, T0);
        user.Deactivate(T0.AddMinutes(1));

        Assert.Empty(EffectivePermissionsCalculator.Calculate(user, [viewer]));
    }
}

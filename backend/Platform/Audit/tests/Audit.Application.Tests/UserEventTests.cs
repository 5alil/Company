using Audit.Application.Features.AuditUsers.Queries.ListAuditUsers;
using Audit.Application.IntegrationEventHandlers.Identity;
using Identity.Contracts.IntegrationEvents;

namespace Audit.Application.Tests;

public class UserEventTests
{
    private readonly Fakes _f = new();

    private UserEventsHandler Handler() => new(_f.Users);

    [Fact]
    public async Task A_registered_user_is_copied_and_active()
    {
        var id = Guid.NewGuid();

        await Handler().HandleAsync(new UserRegistered(id, "ahmed", "ahmed@company.local", "Ahmed Ali", "Local", Fakes.T0), default);

        var user = Assert.Single(_f.Users.All);
        Assert.Equal((id, "ahmed", "Ahmed Ali", true), (user.Id.Value, user.UserName, user.Name, user.IsActive));
    }

    [Fact]
    public async Task An_update_changes_the_profile_and_an_older_update_arriving_late_is_ignored()
    {
        var id = Guid.NewGuid();
        await Handler().HandleAsync(new UserRegistered(id, "ahmed", "a@x", "Ahmed", "Local", Fakes.T0), default);

        await Handler().HandleAsync(new UserUpdated(id, "ahmed", "a@x", "Ahmed Ali", Fakes.T0.AddMinutes(2)), default);
        await Handler().HandleAsync(new UserUpdated(id, "ahmed", "a@x", "Old name", Fakes.T0.AddMinutes(1)), default);

        Assert.Equal("Ahmed Ali", Assert.Single(_f.Users.All).DisplayName);
    }

    [Fact]
    public async Task An_update_of_an_unknown_user_creates_the_copy()
    {
        var id = Guid.NewGuid();

        await Handler().HandleAsync(new UserUpdated(id, "mona", "m@x", "Mona", Fakes.T0), default);

        Assert.Equal("mona", Assert.Single(_f.Users.All).UserName);
    }

    [Fact]
    public async Task A_new_user_with_the_name_of_a_stale_copy_replaces_it()
    {
        // Identity's database was recreated: the same "admin" is registered again with a new id.
        var oldId = Guid.NewGuid();
        var newId = Guid.NewGuid();
        await Handler().HandleAsync(new UserRegistered(oldId, "admin", "admin@x", "Administrator", "Local", Fakes.T0), default);

        await Handler().HandleAsync(new UserRegistered(newId, "Admin", "admin@x", "Administrator", "Local", Fakes.T0.AddMinutes(2)), default);

        Assert.Equal(newId, Assert.Single(_f.Users.All).Id.Value);
    }

    [Fact]
    public async Task A_stale_registration_arriving_after_the_newer_one_is_not_copied()
    {
        var oldId = Guid.NewGuid();
        var newId = Guid.NewGuid();
        await Handler().HandleAsync(new UserRegistered(newId, "admin", "admin@x", "Administrator", "Local", Fakes.T0.AddMinutes(2)), default);

        await Handler().HandleAsync(new UserRegistered(oldId, "admin", "admin@x", "Administrator", "Local", Fakes.T0), default);

        Assert.Equal(newId, Assert.Single(_f.Users.All).Id.Value);
    }

    [Fact]
    public async Task Users_with_different_names_are_all_kept()
    {
        await Handler().HandleAsync(new UserRegistered(Guid.NewGuid(), "ahmed", "a@x", "Ahmed", "Local", Fakes.T0), default);
        await Handler().HandleAsync(new UserRegistered(Guid.NewGuid(), "mona", "m@x", "Mona", "Local", Fakes.T0.AddMinutes(1)), default);

        Assert.Equal(2, _f.Users.All.Count);
    }

    [Fact]
    public async Task Deactivation_and_reactivation_flip_the_status_and_an_unknown_user_is_reported()
    {
        var id = Guid.NewGuid();
        await Handler().HandleAsync(new UserRegistered(id, "ahmed", "a@x", "Ahmed", "Local", Fakes.T0), default);

        Assert.True(await Handler().HandleAsync(new UserDeactivated(id, Fakes.T0.AddMinutes(1)), default));
        Assert.False(_f.Users.All[0].IsActive);
        Assert.True(await Handler().HandleAsync(new UserReactivated(id, Fakes.T0.AddMinutes(2)), default));
        Assert.True(_f.Users.All[0].IsActive);
        Assert.False(await Handler().HandleAsync(new UserDeactivated(Guid.NewGuid(), Fakes.T0), default));
    }

    [Fact]
    public async Task The_user_picker_searches_names_and_limits_the_answer()
    {
        _f.AddUser("ahmed", "Ahmed Ali");
        _f.AddUser("mona", "Mona Hassan");
        _f.AddUser("ahmad", "Ahmad Said");
        var handler = new ListAuditUsersQueryHandler(_f.Users);

        var found = await handler.Handle(new ListAuditUsersQuery("ahm", 1), default);
        var tooMany = await handler.Handle(new ListAuditUsersQuery(null, 51), default);

        Assert.Equal("ahmad", Assert.Single(found.Value).UserName);
        Assert.True(tooMany.IsFailure);
    }
}

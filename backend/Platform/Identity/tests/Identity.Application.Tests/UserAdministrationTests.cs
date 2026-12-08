using BB.Domain;
using Identity.Application.Features.Users.Commands.CreateUser;
using Identity.Application.Features.Users.Commands.DisableUser;
using Identity.Application.Features.Users.Commands.EnsureAdministrator;
using Identity.Application.Features.Users.Commands.ResetPassword;
using Identity.Application.Features.Users.Commands.RevokeUserSessions;
using Identity.Contracts;
using Identity.Contracts.IntegrationEvents;
using Identity.Contracts.SecurityEvents;
using Identity.Domain.Users;
using Identity.Domain.Users.Policies;

namespace Identity.Application.Tests;

public class UserAdministrationTests
{
    private readonly Fakes _fakes = new();

    private CreateUserCommandHandler Create() =>
        new(_fakes.Users, _fakes.Hasher, new PasswordPolicy(), _fakes.Outbox, _fakes.UnitOfWork, _fakes.Clock);

    private async Task<User> CreateJaneAsync()
    {
        var result = await Create().Handle(new CreateUserCommand("Jane", "jane@company.local", "Jane", "Temp-Pass-123"), default);
        return _fakes.Users.All.Single(u => u.Id.Value == result.Value.Id);
    }

    [Fact]
    public async Task Create_stores_a_hashed_temporary_password_and_publishes_UserRegistered()
    {
        var result = await Create().Handle(new CreateUserCommand("Jane", "jane@company.local", "Jane", "Temp-Pass-123"), default);

        Assert.True(result.IsSuccess);
        Assert.Equal("jane", result.Value.UserName);
        Assert.True(result.Value.MustChangePassword);
        Assert.Equal(_fakes.Hasher.Hash("Temp-Pass-123"), _fakes.Users.All.Single().Credential!.PasswordHash);
        var message = Assert.Single(_fakes.Outbox.Messages);
        Assert.Equal(Topics.Users, message.Topic);
        Assert.Equal(result.Value.Id, Assert.IsType<UserRegistered>(message.Event).UserId);
    }

    [Fact]
    public async Task Create_reports_a_weak_password_on_the_InitialPassword_field()
    {
        var result = await Create().Handle(new CreateUserCommand("jane", "jane@company.local", "Jane", "weak"), default);

        Assert.Contains(result.Errors, e => e.Field == CreateUserCommandHandler.PasswordField);
        Assert.Empty(_fakes.Users.All);
    }

    [Fact]
    public async Task Create_refuses_a_taken_user_name_or_email_as_conflicts()
    {
        await CreateJaneAsync();

        var result = await Create().Handle(new CreateUserCommand("JANE", "JANE@company.local", "Other", "Temp-Pass-123"), default);

        Assert.Equal(["UserName", "Email"], result.Errors.Select(e => e.Field));
        Assert.All(result.Errors, e => Assert.Equal(ErrorType.Conflict, e.Type));
        Assert.Single(_fakes.Users.All);
    }

    [Fact]
    public async Task Disable_commits_then_ends_every_session()
    {
        var jane = await CreateJaneAsync();
        _fakes.Sessions.Open[jane.Id] = ["s1", "s2"];
        _fakes.Calls.Clear();

        var result = await new DisableUserCommandHandler(_fakes.Users, _fakes.Sessions, _fakes.Outbox, _fakes.UnitOfWork, _fakes.Clock)
            .Handle(new DisableUserCommand(jane.Id.Value), default);

        Assert.Equal("Disabled", result.Value.Status);
        Assert.Equal(["save", "revoke-all"], _fakes.Calls);
        Assert.Single(_fakes.Outbox.Of<UserDeactivated>());
        Assert.Single(_fakes.Outbox.Of<SessionRevoked>());
        Assert.Empty(await _fakes.Sessions.ListAsync(jane.Id, default));
    }

    [Fact]
    public async Task Disable_an_unknown_user_is_not_found()
    {
        var result = await new DisableUserCommandHandler(_fakes.Users, _fakes.Sessions, _fakes.Outbox, _fakes.UnitOfWork, _fakes.Clock)
            .Handle(new DisableUserCommand(Guid.NewGuid()), default);

        Assert.Equal(ErrorType.NotFound, Assert.Single(result.Errors).Type);
    }

    [Fact]
    public async Task Reset_password_forces_a_change_and_ends_sessions()
    {
        var jane = await CreateJaneAsync();
        jane.ChangePassword(_fakes.Hasher.Hash("Own-Pass-123"), _fakes.Clock.UtcNow);
        _fakes.Sessions.Open[jane.Id] = ["s1"];

        var result = await new ResetPasswordCommandHandler(
                _fakes.Users, _fakes.Hasher, new PasswordPolicy(), _fakes.Sessions, _fakes.Outbox, _fakes.UnitOfWork, _fakes.Clock)
            .Handle(new ResetPasswordCommand(jane.Id.Value, "Reset-Pass-123"), default);

        Assert.True(result.Value.MustChangePassword);
        Assert.Equal(_fakes.Hasher.Hash("Reset-Pass-123"), jane.Credential!.PasswordHash);
        Assert.True(Assert.Single(_fakes.Outbox.Of<PasswordChanged>()).ByAdministrator);
        Assert.Empty(_fakes.Sessions.Open);
    }

    [Fact]
    public async Task Revoking_a_session_the_user_does_not_have_is_not_found()
    {
        var jane = await CreateJaneAsync();
        _fakes.Sessions.Open[jane.Id] = ["s1"];
        var handler = new RevokeUserSessionsCommandHandler(_fakes.Users, _fakes.Sessions, _fakes.Outbox, _fakes.UnitOfWork, _fakes.Clock);

        var missing = await handler.Handle(new RevokeUserSessionsCommand(jane.Id.Value, "other"), default);
        var revoked = await handler.Handle(new RevokeUserSessionsCommand(jane.Id.Value, "s1"), default);

        Assert.Equal(ErrorType.NotFound, Assert.Single(missing.Errors).Type);
        Assert.Equal(1, revoked.Value);
    }

    [Fact]
    public async Task EnsureAdministrator_creates_the_first_user_only()
    {
        var handler = new EnsureAdministratorCommandHandler(_fakes.Users, Create());
        var command = new EnsureAdministratorCommand("admin", "admin@company.local", "Administrator", "ChangeMe-Admin1");

        var first = await handler.Handle(command, default);
        var second = await handler.Handle(command, default);

        Assert.Equal("admin", first.Value!.UserName);
        Assert.True(first.Value.MustChangePassword);
        Assert.Null(second.Value);
        Assert.Single(_fakes.Users.All);
    }
}

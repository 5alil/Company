using Identity.Application.Features.Account;
using Identity.Application.Features.Account.ChangePassword;
using Identity.Application.Features.Account.SignIn;
using Identity.Contracts;
using Identity.Contracts.SecurityEvents;
using Identity.Domain.Users;
using Identity.Domain.Users.Policies;

namespace Identity.Application.Tests;

public class AccountTests
{
    private readonly Fakes _fakes = new();
    private readonly LockoutPolicy _lockout = new() { MaxFailedAttempts = 3, LockoutDuration = TimeSpan.FromMinutes(15) };

    private User AddUser(string password = "Right-Pass1", bool mustChange = false)
    {
        var user = User.CreateLocal("jane", "jane@company.local", "Jane", _fakes.Hasher.Hash(password), mustChange, _fakes.Clock.UtcNow).Value;
        _fakes.Users.Add(user);
        return user;
    }

    private CredentialVerifier Verifier() => new(_fakes.Users, _fakes.Hasher, _fakes.Outbox, _fakes.Clock, _lockout);

    private SignInCommandHandler SignIn() => new(Verifier(), _fakes.Outbox, _fakes.UnitOfWork, _fakes.Clock);

    private ChangePasswordCommandHandler ChangePassword() =>
        new(Verifier(), _fakes.Hasher, new PasswordPolicy(), _fakes.Outbox, _fakes.UnitOfWork, _fakes.Clock);

    [Fact]
    public async Task Unknown_user_gets_the_generic_failure_after_the_same_hashing_work()
    {
        var result = await SignIn().Handle(new SignInCommand("nobody", "whatever"), default);

        Assert.Equal(SignInStatus.InvalidCredentials, result.Status);
        Assert.Equal(1, _fakes.Hasher.DummyVerifications);
        var failed = Assert.Single(_fakes.Outbox.Of<SignInFailed>());
        Assert.Null(failed.UserId);
        Assert.Equal(SecurityReasons.InvalidCredentials, failed.Reason);
        Assert.Equal(Topics.SecurityEvents, _fakes.Outbox.Messages[0].Topic);
        Assert.Equal(1, _fakes.UnitOfWork.Saves);
    }

    [Fact]
    public async Task Correct_password_signs_in_and_records_it()
    {
        var user = AddUser();

        var result = await SignIn().Handle(new SignInCommand(" JANE ", "Right-Pass1"), default);

        Assert.Equal(SignInResult.Succeeded(user.Id.Value), result);
        Assert.Equal(_fakes.Clock.UtcNow, user.LastSignInAtUtc);
        var succeeded = Assert.Single(_fakes.Outbox.Of<SignInSucceeded>());
        Assert.Equal(AuthenticationMethods.Password, succeeded.Method);
    }

    [Fact]
    public async Task Repeated_wrong_passwords_lock_the_account_even_for_the_right_password()
    {
        var user = AddUser();
        var handler = SignIn();

        Assert.Equal(SignInStatus.InvalidCredentials, (await handler.Handle(new SignInCommand("jane", "wrong"), default)).Status);
        Assert.Equal(SignInStatus.InvalidCredentials, (await handler.Handle(new SignInCommand("jane", "wrong"), default)).Status);
        var third = await handler.Handle(new SignInCommand("jane", "wrong"), default);
        var afterwards = await handler.Handle(new SignInCommand("jane", "Right-Pass1"), default);

        Assert.Equal(SignInStatus.LockedOut, third.Status);
        Assert.Equal(_fakes.Clock.UtcNow.AddMinutes(15), third.LockedUntilUtc);
        Assert.Equal(SignInStatus.LockedOut, afterwards.Status);
        Assert.Single(_fakes.Outbox.Of<UserLockedOut>());
        Assert.Null(user.LastSignInAtUtc);
    }

    [Fact]
    public async Task Disabled_user_with_the_right_password_gets_the_generic_failure()
    {
        var user = AddUser();
        user.Disable(_fakes.Clock.UtcNow);

        var result = await SignIn().Handle(new SignInCommand("jane", "Right-Pass1"), default);

        Assert.Equal(SignInStatus.InvalidCredentials, result.Status);
        Assert.Equal(SecurityReasons.Disabled, Assert.Single(_fakes.Outbox.Of<SignInFailed>()).Reason);
    }

    [Fact]
    public async Task Temporary_password_asks_for_a_change_and_opens_no_session()
    {
        var user = AddUser(mustChange: true);

        var result = await SignIn().Handle(new SignInCommand("jane", "Right-Pass1"), default);

        Assert.Equal(SignInResult.PasswordChangeRequired(user.Id.Value), result);
        Assert.Empty(_fakes.Outbox.Of<SignInSucceeded>());
    }

    [Fact]
    public async Task An_old_hash_is_upgraded_on_a_successful_sign_in()
    {
        var user = AddUser();
        _fakes.Hasher.NextNeedsRehash = true;

        await SignIn().Handle(new SignInCommand("jane", "Right-Pass1"), default);

        Assert.Equal(_fakes.Hasher.Hash("Right-Pass1"), user.Credential!.PasswordHash);
        Assert.Equal(1, _fakes.UnitOfWork.Saves);
    }

    [Fact]
    public async Task Change_password_checks_the_policy_first_on_the_NewPassword_field()
    {
        AddUser();

        var result = await ChangePassword().Handle(new ChangePasswordCommand("jane", "Right-Pass1", "weak"), default);

        Assert.True(result.IsFailure);
        Assert.All(result.Errors, e => Assert.Equal(ChangePasswordCommandHandler.NewPasswordField, e.Field));
        Assert.Empty(_fakes.Outbox.Messages);
    }

    [Fact]
    public async Task Change_password_refuses_the_same_password()
    {
        AddUser();

        var result = await ChangePassword().Handle(new ChangePasswordCommand("jane", "Right-Pass1", "Right-Pass1"), default);

        Assert.Equal(ChangePasswordCommandHandler.MustDiffer, Assert.Single(result.Errors));
    }

    [Fact]
    public async Task Change_password_with_a_wrong_current_password_is_a_failed_sign_in()
    {
        AddUser();

        var result = await ChangePassword().Handle(new ChangePasswordCommand("jane", "wrong", "New-Strong-Pass1"), default);

        Assert.Equal(SignInStatus.InvalidCredentials, result.Value.Status);
        Assert.Single(_fakes.Outbox.Of<SignInFailed>());
    }

    [Fact]
    public async Task Change_password_completes_a_required_change_and_signs_in()
    {
        var user = AddUser(mustChange: true);

        var result = await ChangePassword().Handle(new ChangePasswordCommand("jane", "Right-Pass1", "New-Strong-Pass1"), default);

        Assert.Equal(SignInResult.Succeeded(user.Id.Value), result.Value);
        Assert.False(user.Credential!.MustChangePassword);
        Assert.Equal(_fakes.Hasher.Hash("New-Strong-Pass1"), user.Credential.PasswordHash);
        Assert.False(Assert.Single(_fakes.Outbox.Of<PasswordChanged>()).ByAdministrator);
        Assert.Single(_fakes.Outbox.Of<SignInSucceeded>());
    }
}

using BB.Application.Messaging;
using Identity.Application.Abstractions;
using Identity.Domain.Users;
using Identity.Domain.Users.Policies;

namespace Identity.Application.Features.Account;

/// <summary>Result of <see cref="CredentialVerifier.VerifyAsync"/>: the user when the password is right, else the failure to return.</summary>
public sealed record CredentialCheck(User? User, SignInResult? Failure)
{
    public bool IsValid => Failure is null;
}

/// <summary>
/// Checks a user name and password, shared by sign-in and password change. Counts wrong passwords, locks the account
/// after too many, and queues the security events. It changes the user but does not save: the caller commits once.
/// </summary>
public sealed class CredentialVerifier(IUserRepository users, IPasswordHasher hasher, IOutbox outbox, IClock clock, LockoutPolicy lockoutPolicy)
{
    public async Task<CredentialCheck> VerifyAsync(string? userName, string? password, CancellationToken cancellationToken)
    {
        var normalizedUserName = User.NormalizeUserName(userName);
        password ??= string.Empty;
        var now = clock.UtcNow;

        var user = normalizedUserName.Length == 0 ? null : await users.GetByUserNameAsync(normalizedUserName, cancellationToken);
        if (user?.Credential is null)
        {
            // Same hashing work as for a real user, so timing does not reveal that the name is unknown.
            hasher.Verify(null, password);
            if (normalizedUserName.Length > 0)
            {
                outbox.EnqueueSignInFailed(user, normalizedUserName, SecurityReasons.InvalidCredentials, now);
            }

            return new CredentialCheck(null, SignInResult.InvalidCredentials);
        }

        if (user.IsLockedOut(now))
        {
            outbox.EnqueueSignInFailed(user, user.UserName, SecurityReasons.LockedOut, now);
            return new CredentialCheck(null, SignInResult.LockedOut(user.Credential.LockoutEndUtc!.Value));
        }

        var verification = hasher.Verify(user.Credential.PasswordHash, password);
        if (verification == PasswordVerification.Failed)
        {
            outbox.EnqueueSignInFailed(user, user.UserName, SecurityReasons.InvalidCredentials, now);
            var lockedUntil = user.RecordFailedSignIn(now, lockoutPolicy);
            if (lockedUntil is { } until)
            {
                outbox.EnqueueLockedOut(user, until, now);
                return new CredentialCheck(null, SignInResult.LockedOut(until));
            }

            return new CredentialCheck(null, SignInResult.InvalidCredentials);
        }

        // Checked only after a correct password, so a guesser cannot tell a disabled account from a wrong password.
        if (!user.IsActive)
        {
            outbox.EnqueueSignInFailed(user, user.UserName, SecurityReasons.Disabled, now);
            return new CredentialCheck(null, SignInResult.InvalidCredentials);
        }

        if (verification == PasswordVerification.SuccessRehashNeeded)
        {
            user.UpgradePasswordHash(hasher.Hash(password));
        }

        return new CredentialCheck(user, null);
    }
}

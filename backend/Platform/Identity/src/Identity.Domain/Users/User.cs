using System.Text.RegularExpressions;
using BB.Domain;
using Identity.Domain.Users.Enums;
using Identity.Domain.Users.Policies;

namespace Identity.Domain.Users;

/// <summary>
/// Aggregate Root of the Users aggregate: a person who can sign in. Its <see cref="Entity{TId}.Id"/> is the internal user id
/// used by every service. A local user has a <see cref="Credential"/> (password); an SSO user has <see cref="ExternalLogins"/>.
/// </summary>
public sealed partial class User : AggregateRoot<UserId>, IVersioned
{
    private readonly List<ExternalLogin> _externalLogins = [];

    private User(UserId id, string userName, string email, string displayName, UserSource source, DateTime createdAtUtc)
        : base(id)
    {
        UserName = userName;
        Email = email;
        DisplayName = displayName;
        Source = source;
        Status = UserStatus.Active;
        CreatedAtUtc = createdAtUtc;
    }

    /// <summary>Sign-in name, stored lower-case. Unique and never changed.</summary>
    public string UserName { get; private init; }

    /// <summary>Stored lower-case. Unique.</summary>
    public string Email { get; private set; }

    public string DisplayName { get; private set; }

    public UserStatus Status { get; private set; }

    public UserSource Source { get; private init; }

    public LocalCredential? Credential { get; private set; }

    public IReadOnlyCollection<ExternalLogin> ExternalLogins => _externalLogins.AsReadOnly();

    public DateTime CreatedAtUtc { get; private init; }

    public DateTime? UpdatedAtUtc { get; private set; }

    /// <summary>Optimistic-concurrency version (round-2 B-01): 1 when created, +1 with every change a user makes.</summary>
    public long Version { get; private set; } = 1;

    public DateTime? LastSignInAtUtc { get; private set; }

    public bool IsActive => Status == UserStatus.Active;

    /// <summary>Normalizes a user name the way it is stored and looked up.</summary>
    public static string NormalizeUserName(string? userName) => userName?.Trim().ToLowerInvariant() ?? string.Empty;

    /// <summary>Normalizes an email the way it is stored and compared.</summary>
    public static string NormalizeEmail(string? email) => email?.Trim().ToLowerInvariant() ?? string.Empty;

    /// <summary>Creates a user who signs in with a password. <paramref name="passwordHash"/> is already hashed.</summary>
    public static Result<User> CreateLocal(
        string? userName, string? email, string? displayName, string passwordHash, bool mustChangePassword, DateTime nowUtc)
    {
        var errors = new List<Error>();
        var normalizedUserName = ValidateUserName(userName, errors);
        var profile = ValidateProfile(email, displayName, errors);
        if (errors.Count > 0)
        {
            return Result.Failure<User>([.. errors]);
        }

        var user = new User(UserId.New(), normalizedUserName, profile.Email, profile.DisplayName, UserSource.Local, nowUtc)
        {
            Credential = new LocalCredential(passwordHash, mustChangePassword, nowUtc),
        };
        return user;
    }

    public Result UpdateProfile(string? email, string? displayName, DateTime nowUtc)
    {
        var errors = new List<Error>();
        var profile = ValidateProfile(email, displayName, errors);
        if (errors.Count > 0)
        {
            return Result.Failure([.. errors]);
        }

        (Email, DisplayName) = profile;
        UpdatedAtUtc = nowUtc;
        Version++;
        return Result.Success();
    }

    public bool IsLockedOut(DateTime nowUtc) => Credential?.IsLockedOut(nowUtc) == true;

    /// <summary>A wrong password. Returns the lockout end when this attempt locks the account, otherwise null.</summary>
    public DateTime? RecordFailedSignIn(DateTime nowUtc, LockoutPolicy policy) =>
        Credential?.RecordFailure(nowUtc, policy.MaxFailedAttempts, policy.LockoutDuration);

    /// <summary>A completed sign-in: clears failed attempts.</summary>
    public void RecordSuccessfulSignIn(DateTime nowUtc)
    {
        Credential?.RecordSuccess();
        LastSignInAtUtc = nowUtc;
    }

    /// <summary>The user changed their own password (after proving the current one).</summary>
    public Result ChangePassword(string newPasswordHash, DateTime nowUtc)
    {
        if (Credential is null)
        {
            return Result.Failure(UserErrors.NoLocalPassword);
        }

        Credential.Replace(newPasswordHash, mustChangePassword: false, nowUtc);
        UpdatedAtUtc = nowUtc;
        Version++;
        return Result.Success();
    }

    /// <summary>An administrator set a temporary password: it must be changed at the next sign-in. Also unlocks.</summary>
    public Result ResetPassword(string temporaryPasswordHash, DateTime nowUtc)
    {
        if (Credential is null)
        {
            return Result.Failure(UserErrors.NoLocalPassword);
        }

        Credential.Replace(temporaryPasswordHash, mustChangePassword: true, nowUtc);
        UpdatedAtUtc = nowUtc;
        Version++;
        return Result.Success();
    }

    /// <summary>Stores a re-hash of the same password (newer hashing parameters). No other change.</summary>
    public void UpgradePasswordHash(string passwordHash) => Credential?.Rehash(passwordHash);

    /// <summary>Clears a lockout before it ends. Returns false when the user was not locked.</summary>
    public bool Unlock(DateTime nowUtc)
    {
        if (!IsLockedOut(nowUtc))
        {
            return false;
        }

        Credential!.Unlock();
        UpdatedAtUtc = nowUtc;
        Version++;
        return true;
    }

    /// <summary>Stops the user from signing in. Returns false when already disabled.</summary>
    public bool Disable(DateTime nowUtc)
    {
        if (Status == UserStatus.Disabled)
        {
            return false;
        }

        Status = UserStatus.Disabled;
        UpdatedAtUtc = nowUtc;
        Version++;
        return true;
    }

    /// <summary>Lets a disabled user sign in again. Returns false when already active.</summary>
    public bool Enable(DateTime nowUtc)
    {
        if (Status == UserStatus.Active)
        {
            return false;
        }

        Status = UserStatus.Active;
        UpdatedAtUtc = nowUtc;
        Version++;
        return true;
    }

    /// <summary>Links an account of an external identity provider (SSO) to this user.</summary>
    public Result LinkExternalLogin(string? provider, string? subject, DateTime nowUtc)
    {
        provider = provider?.Trim() ?? string.Empty;
        subject = subject?.Trim() ?? string.Empty;
        if (provider.Length is 0 or > UserErrors.ProviderMaxLength || subject.Length is 0 or > UserErrors.SubjectMaxLength)
        {
            return Result.Failure(UserErrors.ExternalLoginInvalid);
        }

        if (_externalLogins.Any(l => l.Provider == provider && l.Subject == subject))
        {
            return Result.Failure(UserErrors.ExternalLoginAlreadyLinked);
        }

        _externalLogins.Add(new ExternalLogin(provider, subject, nowUtc));
        UpdatedAtUtc = nowUtc;
        Version++;
        return Result.Success();
    }

    private static string ValidateUserName(string? userName, List<Error> errors)
    {
        var normalized = NormalizeUserName(userName);
        if (normalized.Length == 0)
        {
            errors.Add(UserErrors.UserNameRequired);
        }
        else if (normalized.Length is < UserErrors.UserNameMinLength or > UserErrors.UserNameMaxLength || !UserNamePattern().IsMatch(normalized))
        {
            errors.Add(UserErrors.UserNameInvalid);
        }

        return normalized;
    }

    private static (string Email, string DisplayName) ValidateProfile(string? email, string? displayName, List<Error> errors)
    {
        var normalizedEmail = NormalizeEmail(email);
        if (normalizedEmail.Length == 0)
        {
            errors.Add(UserErrors.EmailRequired);
        }
        else if (normalizedEmail.Length > UserErrors.EmailMaxLength || !EmailPattern().IsMatch(normalizedEmail))
        {
            errors.Add(UserErrors.EmailInvalid);
        }

        var trimmedName = displayName?.Trim() ?? string.Empty;
        if (trimmedName.Length == 0)
        {
            errors.Add(UserErrors.DisplayNameRequired);
        }
        else if (trimmedName.Length > UserErrors.DisplayNameMaxLength)
        {
            errors.Add(UserErrors.DisplayNameTooLong);
        }

        return (normalizedEmail, trimmedName);
    }

    [GeneratedRegex("^[a-z0-9][a-z0-9._@-]*$")]
    private static partial Regex UserNamePattern();

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")]
    private static partial Regex EmailPattern();

#pragma warning disable CS8618 // Used by EF Core only.
    private User()
        : base(default)
    {
    }
#pragma warning restore CS8618
}

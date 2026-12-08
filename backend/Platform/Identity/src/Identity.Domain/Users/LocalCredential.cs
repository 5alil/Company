namespace Identity.Domain.Users;

/// <summary>
/// Password of a local user and its sign-in protection (failed attempts, lockout). Part of the User aggregate:
/// changed only through <see cref="User"/>. Users created by SSO have none.
/// </summary>
public sealed class LocalCredential
{
    internal LocalCredential(string passwordHash, bool mustChangePassword, DateTime nowUtc)
    {
        PasswordHash = passwordHash;
        MustChangePassword = mustChangePassword;
        PasswordChangedAtUtc = nowUtc;
    }

    /// <summary>Salted, slow hash of the password (never the password itself).</summary>
    public string PasswordHash { get; private set; }

    /// <summary>The user must choose a new password before the next sign-in completes (new user, admin reset).</summary>
    public bool MustChangePassword { get; private set; }

    public int FailedAttempts { get; private set; }

    /// <summary>Until when sign-in is refused, if locked.</summary>
    public DateTime? LockoutEndUtc { get; private set; }

    public DateTime PasswordChangedAtUtc { get; private set; }

    internal bool IsLockedOut(DateTime nowUtc) => LockoutEndUtc > nowUtc;

    /// <summary>Counts a failure; returns the lockout end when this failure locks the account.</summary>
    internal DateTime? RecordFailure(DateTime nowUtc, int maxFailedAttempts, TimeSpan lockoutDuration)
    {
        if (LockoutEndUtc <= nowUtc)
        {
            // The previous lockout is over: start counting again.
            LockoutEndUtc = null;
            FailedAttempts = 0;
        }

        FailedAttempts++;
        if (FailedAttempts < maxFailedAttempts)
        {
            return null;
        }

        LockoutEndUtc = nowUtc + lockoutDuration;
        FailedAttempts = 0;
        return LockoutEndUtc;
    }

    internal void RecordSuccess()
    {
        FailedAttempts = 0;
        LockoutEndUtc = null;
    }

    internal void Replace(string passwordHash, bool mustChangePassword, DateTime nowUtc)
    {
        PasswordHash = passwordHash;
        MustChangePassword = mustChangePassword;
        PasswordChangedAtUtc = nowUtc;
        RecordSuccess();
    }

    /// <summary>Hash upgrade after a successful sign-in (same password, newer hashing parameters).</summary>
    internal void Rehash(string passwordHash) => PasswordHash = passwordHash;

    internal void Unlock() => RecordSuccess();

#pragma warning disable CS8618 // Used by EF Core only.
    private LocalCredential()
    {
    }
#pragma warning restore CS8618
}

namespace Identity.Application.Features.Account;

/// <summary>How a password check ended.</summary>
public enum SignInStatus
{
    /// <summary>Identity proven: the caller may open a session.</summary>
    Succeeded,

    /// <summary>Password correct, but the user must choose a new one first (no session yet).</summary>
    PasswordChangeRequired,

    /// <summary>Unknown user, wrong password or disabled user: one answer for all, so it reveals nothing.</summary>
    InvalidCredentials,

    /// <summary>Too many wrong passwords; refused until <see cref="SignInResult.LockedUntilUtc"/>.</summary>
    LockedOut,
}

/// <summary>Outcome of a sign-in or a password change.</summary>
public sealed record SignInResult(SignInStatus Status, Guid? UserId = null, DateTime? LockedUntilUtc = null)
{
    public static SignInResult Succeeded(Guid userId) => new(SignInStatus.Succeeded, userId);

    public static SignInResult PasswordChangeRequired(Guid userId) => new(SignInStatus.PasswordChangeRequired, userId);

    public static readonly SignInResult InvalidCredentials = new(SignInStatus.InvalidCredentials);

    public static SignInResult LockedOut(DateTime lockedUntilUtc) => new(SignInStatus.LockedOut, LockedUntilUtc: lockedUntilUtc);
}

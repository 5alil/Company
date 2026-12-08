namespace Identity.Domain.Users.Policies;

/// <summary>When repeated wrong passwords lock a local account, and for how long (<c>Identity:LockoutPolicy</c>).</summary>
public sealed record LockoutPolicy
{
    /// <summary>Consecutive failed sign-ins that lock the account.</summary>
    public int MaxFailedAttempts { get; init; } = 5;

    public TimeSpan LockoutDuration { get; init; } = TimeSpan.FromMinutes(15);
}

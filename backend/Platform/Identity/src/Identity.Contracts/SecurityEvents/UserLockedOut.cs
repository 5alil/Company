namespace Identity.Contracts.SecurityEvents;

/// <summary>Too many wrong passwords: the account is locked until <paramref name="LockedUntilUtc"/>.</summary>
public sealed record UserLockedOut(Guid UserId, string UserName, DateTime LockedUntilUtc, DateTime OccurredAtUtc);

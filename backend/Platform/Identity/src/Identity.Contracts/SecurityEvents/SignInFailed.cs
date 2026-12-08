namespace Identity.Contracts.SecurityEvents;

/// <summary>
/// A sign-in was refused. <paramref name="UserId"/> is null when no user has <paramref name="UserName"/>.
/// <paramref name="Reason"/>: <c>InvalidCredentials</c>, <c>LockedOut</c> or <c>Disabled</c>.
/// </summary>
public sealed record SignInFailed(Guid? UserId, string UserName, string Reason, DateTime OccurredAtUtc);

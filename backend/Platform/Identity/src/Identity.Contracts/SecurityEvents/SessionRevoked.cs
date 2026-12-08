namespace Identity.Contracts.SecurityEvents;

/// <summary>
/// Sessions were ended before they expired. <paramref name="SessionId"/> is null when every session of the user was revoked.
/// <paramref name="Reason"/>: <c>Administrator</c>, <c>UserDisabled</c>, <c>PasswordReset</c> or <c>SessionExpired</c>.
/// </summary>
public sealed record SessionRevoked(Guid UserId, string? SessionId, string Reason, DateTime OccurredAtUtc);

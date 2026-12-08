namespace Identity.Contracts.IntegrationEvents;

/// <summary>A user's profile changed. Carries the full profile, so a consumer needs no call back to Identity.</summary>
public sealed record UserUpdated(Guid UserId, string UserName, string Email, string DisplayName, DateTime OccurredAtUtc);

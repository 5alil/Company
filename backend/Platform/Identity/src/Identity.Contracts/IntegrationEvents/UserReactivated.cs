namespace Identity.Contracts.IntegrationEvents;

/// <summary>A disabled user was enabled again.</summary>
public sealed record UserReactivated(Guid UserId, DateTime OccurredAtUtc);

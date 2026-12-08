namespace Identity.Contracts.IntegrationEvents;

/// <summary>A user was disabled: their sessions are revoked and they cannot sign in. Authorization answers with an empty permission snapshot.</summary>
public sealed record UserDeactivated(Guid UserId, DateTime OccurredAtUtc);

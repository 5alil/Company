namespace Identity.Contracts.IntegrationEvents;

/// <summary>A user was created (by an administrator, or by a first SSO sign-in). Carries the full profile.</summary>
/// <param name="Source"><c>Local</c> or <c>External</c>.</param>
public sealed record UserRegistered(Guid UserId, string UserName, string Email, string DisplayName, string Source, DateTime OccurredAtUtc);

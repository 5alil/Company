namespace Identity.Contracts.SecurityEvents;

/// <summary>A password changed: by the user (<paramref name="ByAdministrator"/> false) or reset by an administrator.</summary>
public sealed record PasswordChanged(Guid UserId, bool ByAdministrator, DateTime OccurredAtUtc);

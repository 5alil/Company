namespace Identity.Contracts.SecurityEvents;

/// <summary>A user proved their identity. <paramref name="Method"/>: <c>pwd</c> (local password) or <c>ext</c> (SSO).</summary>
public sealed record SignInSucceeded(Guid UserId, string UserName, string Method, DateTime OccurredAtUtc);

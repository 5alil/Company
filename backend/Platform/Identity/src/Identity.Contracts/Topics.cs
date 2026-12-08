namespace Identity.Contracts;

/// <summary>Kafka topics published by the Identity service. Consumers reference these constants, never a string copy.</summary>
public static class Topics
{
    /// <summary>
    /// User lifecycle: <see cref="IntegrationEvents.UserRegistered"/>, <see cref="IntegrationEvents.UserUpdated"/>,
    /// <see cref="IntegrationEvents.UserDeactivated"/>, <see cref="IntegrationEvents.UserReactivated"/>.
    /// Key = user id, so one user's events stay in order. Consumers: Authorization, Audit.
    /// </summary>
    public const string Users = "identity.users.v1";

    /// <summary>
    /// Security events for the audit trail: <see cref="SecurityEvents.SignInSucceeded"/>, <see cref="SecurityEvents.SignInFailed"/>,
    /// <see cref="SecurityEvents.UserLockedOut"/>, <see cref="SecurityEvents.PasswordChanged"/>, <see cref="SecurityEvents.SessionRevoked"/>.
    /// Key = user id (or the attempted user name when no user matched). Consumer: Audit.
    /// </summary>
    public const string SecurityEvents = "identity.security-events.v1";
}

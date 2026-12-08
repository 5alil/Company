using BB.Application.Messaging;
using Identity.Contracts;
using Identity.Contracts.SecurityEvents;
using Identity.Domain.Users;

namespace Identity.Application.Features.Account;

/// <summary>
/// Queues the security events (Identity.Contracts) in the outbox, for the audit trail. Key = user id, or the attempted
/// user name when no user matched.
/// </summary>
internal static class SecurityEventMessages
{
    public const string MethodPassword = AuthenticationMethods.Password;

    public static void EnqueueSignInSucceeded(this IOutbox outbox, User user, string method, DateTime nowUtc) =>
        outbox.Enqueue(Topics.SecurityEvents, user.Id.ToString(), new SignInSucceeded(user.Id.Value, user.UserName, method, nowUtc));

    public static void EnqueueSignInFailed(this IOutbox outbox, User? user, string userName, string reason, DateTime nowUtc) =>
        outbox.Enqueue(
            Topics.SecurityEvents,
            user?.Id.ToString() ?? $"unknown:{userName}",
            new SignInFailed(user?.Id.Value, userName, reason, nowUtc));

    public static void EnqueueLockedOut(this IOutbox outbox, User user, DateTime lockedUntilUtc, DateTime nowUtc) =>
        outbox.Enqueue(Topics.SecurityEvents, user.Id.ToString(), new UserLockedOut(user.Id.Value, user.UserName, lockedUntilUtc, nowUtc));

    public static void EnqueuePasswordChanged(this IOutbox outbox, User user, bool byAdministrator, DateTime nowUtc) =>
        outbox.Enqueue(Topics.SecurityEvents, user.Id.ToString(), new PasswordChanged(user.Id.Value, byAdministrator, nowUtc));

    public static void EnqueueSessionRevoked(this IOutbox outbox, UserId userId, string? sessionId, string reason, DateTime nowUtc) =>
        outbox.Enqueue(Topics.SecurityEvents, userId.ToString(), new SessionRevoked(userId.Value, sessionId, reason, nowUtc));
}

/// <summary>Reason codes carried by the security events.</summary>
public static class SecurityReasons
{
    public const string InvalidCredentials = "InvalidCredentials";
    public const string LockedOut = "LockedOut";
    public const string Disabled = "Disabled";
    public const string Administrator = "Administrator";
    public const string UserDisabled = "UserDisabled";
    public const string PasswordReset = "PasswordReset";
    public const string SessionExpired = "SessionExpired";
}

/// <summary>Values of the <c>amr</c> claim and of <c>SignInSucceeded.Method</c> (RFC 8176 names).</summary>
public static class AuthenticationMethods
{
    public const string Password = "pwd";
}

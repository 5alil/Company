namespace Identity.Application.Features.Users.Commands.RevokeUserSessions;

/// <summary>Command: an administrator ends one session of a user (<paramref name="SessionId"/>), or all of them (null).</summary>
public sealed record RevokeUserSessionsCommand(Guid UserId, string? SessionId);

namespace Identity.Application.Features.Users.Queries.ListUserSessions;

/// <summary>Query: the sessions of one user, newest first.</summary>
public sealed record ListUserSessionsQuery(Guid UserId);

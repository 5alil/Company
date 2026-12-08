namespace AuthZ.Application.Features.UserAccess.Queries.GetUserAccess;

/// <summary>A user's roles and effective permissions (read-only view, decision D8).</summary>
public sealed record GetUserAccessQuery(Guid UserId);

namespace AuthZ.Application.Features.Overview.Queries.GetOverview;

/// <summary>Numbers for the admin console's home page.</summary>
/// <param name="WaitingUsers">How many users with no role to list (1-20).</param>
public sealed record GetOverviewQuery(int WaitingUsers = 5);

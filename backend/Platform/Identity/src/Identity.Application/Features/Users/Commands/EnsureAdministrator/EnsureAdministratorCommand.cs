namespace Identity.Application.Features.Users.Commands.EnsureAdministrator;

/// <summary>
/// Command run at startup: when there is no user at all, create the first administrator account (local password,
/// must be changed at first sign-in). Values come from configuration (<c>Identity:Seed</c>).
/// </summary>
public sealed record EnsureAdministratorCommand(string? UserName, string? Email, string? DisplayName, string? Password);

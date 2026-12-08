namespace Identity.Application.Features.Users.Commands.CreateUser;

/// <summary>Command: an administrator creates a local user with a temporary password (changed at first sign-in).</summary>
public sealed record CreateUserCommand(string? UserName, string? Email, string? DisplayName, string? InitialPassword);

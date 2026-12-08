namespace Identity.Application.Features.Users.Commands.DisableUser;

/// <summary>Command: stop a user from signing in and end their sessions.</summary>
public sealed record DisableUserCommand(Guid Id);

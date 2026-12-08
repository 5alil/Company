namespace Identity.Application.Features.Users.Commands.EnableUser;

/// <summary>Command: let a disabled user sign in again.</summary>
public sealed record EnableUserCommand(Guid Id);

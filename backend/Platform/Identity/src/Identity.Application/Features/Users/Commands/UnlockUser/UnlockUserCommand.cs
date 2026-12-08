namespace Identity.Application.Features.Users.Commands.UnlockUser;

/// <summary>Command: end a lockout (too many wrong passwords) before it expires.</summary>
public sealed record UnlockUserCommand(Guid Id);

namespace Identity.Application.Features.Users.Commands.UpdateUser;

/// <summary>Command: change a user's email and display name. The user name never changes.</summary>
/// <param name="Version">The version the client read (round-2 B-01); a stale one answers 409.</param>
public sealed record UpdateUserCommand(Guid Id, string? Email, string? DisplayName, long? Version = null);

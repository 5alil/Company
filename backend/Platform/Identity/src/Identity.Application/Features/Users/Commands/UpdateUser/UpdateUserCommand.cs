namespace Identity.Application.Features.Users.Commands.UpdateUser;

/// <summary>Command: change a user's email and display name. The user name never changes.</summary>
public sealed record UpdateUserCommand(Guid Id, string? Email, string? DisplayName);

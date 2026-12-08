namespace Identity.Application.Features.Users.Commands.ResetPassword;

/// <summary>Command: an administrator sets a temporary password. The user must change it at the next sign-in.</summary>
public sealed record ResetPasswordCommand(Guid Id, string? NewPassword);

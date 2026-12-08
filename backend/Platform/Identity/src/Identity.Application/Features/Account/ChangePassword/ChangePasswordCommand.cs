namespace Identity.Application.Features.Account.ChangePassword;

/// <summary>
/// Command: a user replaces their own password, proving the current one. Also completes a sign-in that needed a
/// password change (new user, administrator reset).
/// </summary>
public sealed record ChangePasswordCommand(string? UserName, string? CurrentPassword, string? NewPassword);

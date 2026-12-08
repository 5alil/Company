using System.ComponentModel;

namespace Identity.Api.Requests;

/// <summary>Body of <c>POST /account/change-password</c>.</summary>
[Description("A user replaces their own password. Also completes a sign-in that answered `PasswordChangeRequired`.")]
public sealed record ChangePasswordRequest(
    [property: Description("User name (case-insensitive).")] string? UserName,
    [property: Description("The current (or temporary) password.")] string? CurrentPassword,
    [property: Description("The new password; must follow the password policy and differ from the current one.")] string? NewPassword,
    [property: Description("The authorization request to continue after the change, as for login.")] string? ReturnUrl);

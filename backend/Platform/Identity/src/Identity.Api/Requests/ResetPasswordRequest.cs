using System.ComponentModel;

namespace Identity.Api.Requests;

/// <summary>Body of <c>POST /users/{id}/reset-password</c>.</summary>
[Description("Temporary password set by an administrator. The user must change it at the next sign-in.")]
public sealed record ResetPasswordRequest(
    [property: Description("Temporary password; must follow the password policy.")] string? NewPassword);

using System.ComponentModel;

namespace Identity.Api.Requests;

/// <summary>Body of <c>POST /users</c>.</summary>
[Description("A new local user. The initial password is temporary: the user must change it at the first sign-in.")]
public sealed record CreateUserRequest(
    [property: Description("3-64 characters: lower-case letters, digits, '.', '_', '@', '-'. Stored lower-case, unique, never changes.")] string? UserName,
    [property: Description("Email address, unique (case-insensitive).")] string? Email,
    [property: Description("Name shown in the apps, 1-200 characters.")] string? DisplayName,
    [property: Description("Temporary password; must follow the password policy.")] string? InitialPassword);

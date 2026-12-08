using System.ComponentModel;

namespace Identity.Api.Requests;

/// <summary>Body of <c>POST /account/login</c>.</summary>
[Description("Local sign-in with a user name and password.")]
public sealed record LoginRequest(
    [property: Description("User name (case-insensitive).")] string? UserName,
    [property: Description("Password.")] string? Password,
    [property: Description("The authorization request to continue after sign-in: the `returnUrl` the login page was opened with.")] string? ReturnUrl);

using System.ComponentModel;

namespace Identity.Api.Responses;

/// <summary>Answer of a successful password check.</summary>
[Description("`Succeeded`: go to `returnUrl` to finish the sign-in. `PasswordChangeRequired`: call /account/change-password first.")]
public sealed record LoginResponse(
    [property: Description("`Succeeded` or `PasswordChangeRequired`.")] string Status,
    [property: Description("Where to send the browser next (the authorization request), when it was given and is valid.")] string? ReturnUrl);

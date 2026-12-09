using System.ComponentModel;

namespace Identity.Api.Requests;

/// <summary>Body of <c>PUT /users/{id}</c>.</summary>
[Description("Profile of a user. The user name cannot be changed.")]
public sealed record UpdateUserRequest(
    [property: Description("Email address, unique (case-insensitive).")] string? Email,
    [property: Description("Name shown in the apps, 1-200 characters.")] string? DisplayName,
    [property: Description("The `version` of the user as it was read. A different current version answers 409 (someone else saved in between).")] long? Version = null);

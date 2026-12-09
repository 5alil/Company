namespace Identity.Application.Features.Users;

/// <summary>Read model of a user, as returned by the API. Never contains the password hash.</summary>
/// <param name="Status"><c>Active</c> or <c>Disabled</c>.</param>
/// <param name="Source"><c>Local</c> (password) or <c>External</c> (SSO).</param>
/// <param name="LockedUntilUtc">Set while too many wrong passwords block sign-in.</param>
/// <param name="MustChangePassword">The next sign-in asks for a new password (new user, administrator reset).</param>
public sealed record UserDto(
    Guid Id,
    string UserName,
    string Email,
    string DisplayName,
    string Status,
    string Source,
    DateTime? LockedUntilUtc,
    bool MustChangePassword,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc,
    DateTime? LastSignInAtUtc,
    long Version);

/// <summary>One page of results.</summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int TotalCount, int Page, int PageSize);

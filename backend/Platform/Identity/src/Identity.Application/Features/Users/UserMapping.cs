using Identity.Domain.Users;

namespace Identity.Application.Features.Users;

/// <summary>User aggregate → <see cref="UserDto"/>. Also used by the Infrastructure read store.</summary>
public static class UserMapping
{
    public static UserDto ToDto(this User user, DateTime nowUtc) => new(
        user.Id.Value,
        user.UserName,
        user.Email,
        user.DisplayName,
        user.Status.ToString(),
        user.Source.ToString(),
        user.IsLockedOut(nowUtc) ? user.Credential!.LockoutEndUtc : null,
        user.Credential?.MustChangePassword ?? false,
        user.CreatedAtUtc,
        user.UpdatedAtUtc,
        user.LastSignInAtUtc,
        user.Version);
}

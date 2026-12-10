using BB.Application.Paging;

namespace Identity.Application.Features.Users.Queries;

/// <summary>Read side of users: projects straight to DTOs (no aggregate loading). Implemented in Infrastructure.</summary>
public interface IUserReadStore
{
    /// <param name="status"><c>Active</c>, <c>Disabled</c>, or null for both.</param>
    /// <param name="nowUtc">Used to tell whether a lockout is still running.</param>
    Task<PagedResult<UserDto>> ListAsync(string? search, string? status, int page, int pageSize, DateTime nowUtc, CancellationToken cancellationToken);

    Task<UserDto?> GetByIdAsync(Guid id, DateTime nowUtc, CancellationToken cancellationToken);
}

using BB.Application.Paging;
using Identity.Application.Features.Users.Queries;
using Identity.Application.Features.Users;
using Identity.Domain.Users.Enums;
using Identity.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.ReadModels;

/// <summary>Read side: no tracking. Loads one page of users (with their credential row) and maps it to <see cref="UserDto"/>.</summary>
internal sealed class UserReadStore(IdentityDbContext db) : IUserReadStore
{
    public async Task<PagedResult<UserDto>> ListAsync(
        string? search, string? status, int page, int pageSize, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var query = db.Users.AsNoTracking();
        if (search is not null)
        {
            var term = search.ToUpperInvariant();
            query = query.Where(u =>
                u.UserName.ToUpper().Contains(term) ||
                u.Email.ToUpper().Contains(term) ||
                u.DisplayName.ToUpper().Contains(term));
        }

        if (Enum.TryParse<UserStatus>(status, out var parsedStatus))
        {
            query = query.Where(u => u.Status == parsedStatus);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var users = await query
            .OrderBy(u => u.UserName)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<UserDto>([.. users.Select(u => u.ToDto(nowUtc))], totalCount, page, pageSize);
    }

    public async Task<UserDto?> GetByIdAsync(Guid id, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var userId = new UserId(id);
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        return user?.ToDto(nowUtc);
    }
}

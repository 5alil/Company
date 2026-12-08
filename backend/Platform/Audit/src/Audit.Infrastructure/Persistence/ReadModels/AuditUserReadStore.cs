using Audit.Application.Features.AuditUsers.Queries;
using Audit.Application.Features.AuditUsers.Queries.ListAuditUsers;
using Microsoft.EntityFrameworkCore;

namespace Audit.Infrastructure.Persistence.ReadModels;

/// <summary>Read side of the user copy: the "who" picker.</summary>
internal sealed class AuditUserReadStore(AuditDbContext db) : IAuditUserReadStore
{
    public async Task<IReadOnlyList<AuditUserDto>> SearchAsync(string? search, int limit, CancellationToken cancellationToken)
    {
        var query = db.Users.AsNoTracking();
        if (search is not null)
        {
            var term = search.ToUpperInvariant();
            query = query.Where(u =>
                u.UserName.ToUpper().Contains(term) ||
                u.DisplayName.ToUpper().Contains(term) ||
                u.Email.ToUpper().Contains(term));
        }

        return await query
            .OrderBy(u => u.UserName)
            .Take(limit)
            .Select(u => new AuditUserDto(u.Id.Value, u.UserName, u.DisplayName, u.Email, u.IsActive))
            .ToListAsync(cancellationToken);
    }
}

using Audit.Application.Features.AuditUsers.Queries.ListAuditUsers;

namespace Audit.Application.Features.AuditUsers.Queries;

/// <summary>Read side of the user copy (no tracking).</summary>
public interface IAuditUserReadStore
{
    Task<IReadOnlyList<AuditUserDto>> SearchAsync(string? search, int limit, CancellationToken cancellationToken);
}

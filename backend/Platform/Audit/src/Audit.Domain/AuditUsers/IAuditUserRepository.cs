namespace Audit.Domain.AuditUsers;

/// <summary>Write side of the user copy.</summary>
public interface IAuditUserRepository
{
    Task<AuditUser?> GetByIdAsync(AuditUserId id, CancellationToken cancellationToken);

    void Add(AuditUser user);
}

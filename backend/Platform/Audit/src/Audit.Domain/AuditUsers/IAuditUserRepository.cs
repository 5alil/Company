namespace Audit.Domain.AuditUsers;

/// <summary>Write side of the user copy.</summary>
public interface IAuditUserRepository
{
    Task<AuditUser?> GetByIdAsync(AuditUserId id, CancellationToken cancellationToken);

    /// <summary>The copies with this user name (case ignored), the ones added in the current unit of work included.</summary>
    Task<IReadOnlyList<AuditUser>> ListByUserNameAsync(string userName, CancellationToken cancellationToken);

    void Add(AuditUser user);

    void Remove(AuditUser user);
}

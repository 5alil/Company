using AuthZ.Domain.Roles;

namespace AuthZ.Domain.UserAccess;

/// <summary>Repository for the UserAccess aggregate (user copy with its role assignments).</summary>
public interface IUserAccessRepository
{
    Task<UserAccess?> GetByIdAsync(UserId id, CancellationToken cancellationToken);

    /// <summary>Every user who holds <paramref name="roleId"/>.</summary>
    Task<IReadOnlyList<UserAccess>> ListByRoleAsync(RoleId roleId, CancellationToken cancellationToken);

    /// <summary>Active users holding <paramref name="roleId"/>, other than <paramref name="excludeId"/>.</summary>
    Task<int> CountActiveWithRoleAsync(RoleId roleId, UserId? excludeId, CancellationToken cancellationToken);

    /// <summary>Users whose user name is <paramref name="userName"/> (the copy may hold a stale twin after a reset of Identity).</summary>
    Task<IReadOnlyList<UserAccess>> ListByUserNameAsync(string userName, CancellationToken cancellationToken);

    /// <summary>Users who hold a role or had a snapshot published: the ones whose snapshot must be in the topic.</summary>
    Task<IReadOnlyList<UserAccess>> ListWithAccessAsync(CancellationToken cancellationToken);

    void Add(UserAccess user);
}

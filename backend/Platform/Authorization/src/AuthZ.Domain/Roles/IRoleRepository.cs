namespace AuthZ.Domain.Roles;

/// <summary>Repository for the Roles aggregate (a role with its permission codes).</summary>
public interface IRoleRepository
{
    Task<Role?> GetByIdAsync(RoleId id, CancellationToken cancellationToken);

    Task<IReadOnlyList<Role>> GetByIdsAsync(IEnumerable<RoleId> ids, CancellationToken cancellationToken);

    Task<IReadOnlyList<Role>> ListAsync(CancellationToken cancellationToken);

    /// <summary>True when another role (not <paramref name="excludeId"/>) has this upper-case name.</summary>
    Task<bool> NameExistsAsync(string normalizedName, RoleId? excludeId, CancellationToken cancellationToken);

    /// <summary>The role with this upper-case name, if any.</summary>
    Task<Role?> GetByNameAsync(string normalizedName, CancellationToken cancellationToken);

    void Add(Role role);

    void Remove(Role role);
}

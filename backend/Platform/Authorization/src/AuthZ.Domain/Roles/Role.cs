using AuthZ.Domain.PermissionCatalog.ValueObjects;
using AuthZ.Domain.Roles.Events;
using AuthZ.Domain.Roles.ValueObjects;
using BB.Domain;

namespace AuthZ.Domain.Roles;

/// <summary>
/// Aggregate Root of the Roles aggregate: a named set of permissions (decision D7). Users get permissions only through
/// roles (D8). A <see cref="IsSystem"/> role is seeded and kept in step by the service itself: admins can assign it, but
/// cannot change or delete it, so the platform can never lose its administrators' permissions.
/// </summary>
public sealed class Role : AggregateRoot<RoleId>, IVersioned
{
    private readonly List<RolePermission> _permissions = [];

    private Role(RoleId id, RoleName name, string? description, bool isSystem, DateTime createdAtUtc)
        : base(id)
    {
        Name = name.Value;
        NormalizedName = name.Normalized;
        Description = description;
        IsSystem = isSystem;
        CreatedAtUtc = createdAtUtc;
    }

    public string Name { get; private set; }

    /// <summary>Upper-case name, unique.</summary>
    public string NormalizedName { get; private set; }

    public string? Description { get; private set; }

    public bool IsSystem { get; private init; }

    /// <summary>Permission codes, ordered.</summary>
    public IReadOnlyList<string> Permissions => [.. _permissions.Select(p => p.PermissionCode).Order(StringComparer.Ordinal)];

    /// <summary>The rows behind <see cref="Permissions"/> (persistence).</summary>
    public IReadOnlyCollection<RolePermission> PermissionEntries => _permissions.AsReadOnly();

    public DateTime CreatedAtUtc { get; private init; }

    public DateTime? UpdatedAtUtc { get; private set; }

    /// <summary>Optimistic-concurrency version (round-2 B-01): 1 when created, +1 with every change a user makes.</summary>
    public long Version { get; private set; } = 1;

    /// <summary>A role made by an admin. Codes must be well formed; whether they are in the catalog is checked by the caller.</summary>
    public static Result<Role> Create(string? name, string? description, IEnumerable<string> permissionCodes, DateTime nowUtc) =>
        Build(RoleId.New(), name, description, permissionCodes, isSystem: false, nowUtc);

    /// <summary>A role seeded by the service (fixed id), e.g. "Platform Administrator".</summary>
    public static Result<Role> CreateSystem(RoleId id, string name, string? description, IEnumerable<string> permissionCodes, DateTime nowUtc) =>
        Build(id, name, description, permissionCodes, isSystem: true, nowUtc);

    /// <summary>Replaces name, description and permissions. Returns true when the permissions changed (users must be told).</summary>
    public Result<bool> Update(string? name, string? description, IEnumerable<string> permissionCodes, DateTime nowUtc)
    {
        if (IsSystem)
        {
            return Result.Failure<bool>(RoleErrors.SystemRoleReadOnly);
        }

        return Apply(name, description, permissionCodes, nowUtc);
    }

    /// <summary>Brings a system role in step with its definition in code. Returns true when the permissions changed.</summary>
    public Result<bool> SyncSystemDefinition(string name, string? description, IEnumerable<string> permissionCodes, DateTime nowUtc)
    {
        if (!IsSystem)
        {
            throw new InvalidOperationException("Only a system role is defined in code.");
        }

        return Apply(name, description, permissionCodes, nowUtc);
    }

    /// <summary>System roles are never deleted.</summary>
    public Result EnsureCanBeDeleted() => IsSystem ? Result.Failure(RoleErrors.SystemRoleReadOnly) : Result.Success();

    private static Result<Role> Build(
        RoleId id, string? name, string? description, IEnumerable<string> permissionCodes, bool isSystem, DateTime nowUtc)
    {
        var errors = new List<Error>();
        var roleName = Validate(name, description, permissionCodes, errors, out var codes);
        if (errors.Count > 0)
        {
            return Result.Failure<Role>([.. errors]);
        }

        var role = new Role(id, roleName, Normalize(description), isSystem, nowUtc);
        role.Raise(new RoleCreated(id, role.Name, isSystem));
        role.SetPermissions(codes);
        return role;
    }

    private Result<bool> Apply(string? name, string? description, IEnumerable<string> permissionCodes, DateTime nowUtc)
    {
        var errors = new List<Error>();
        var roleName = Validate(name, description, permissionCodes, errors, out var codes);
        if (errors.Count > 0)
        {
            return Result.Failure<bool>([.. errors]);
        }

        var nameChanged = Name != roleName.Value || Description != Normalize(description);
        Name = roleName.Value;
        NormalizedName = roleName.Normalized;
        Description = Normalize(description);
        var permissionsChanged = SetPermissions(codes);
        if (nameChanged || permissionsChanged)
        {
            UpdatedAtUtc = nowUtc;
            Version++;
        }

        return permissionsChanged;
    }

    private bool SetPermissions(IReadOnlySet<string> codes)
    {
        var removed = _permissions.Where(p => !codes.Contains(p.PermissionCode)).ToList();
        var added = codes.Where(c => _permissions.All(p => p.PermissionCode != c)).Order(StringComparer.Ordinal).ToList();

        foreach (var permission in removed)
        {
            _permissions.Remove(permission);
            Raise(new PermissionRevokedFromRole(Id, permission.PermissionCode));
        }

        foreach (var code in added)
        {
            _permissions.Add(new RolePermission(code));
            Raise(new PermissionGrantedToRole(Id, code));
        }

        return removed.Count > 0 || added.Count > 0;
    }

    private static RoleName Validate(
        string? name, string? description, IEnumerable<string> permissionCodes, List<Error> errors, out IReadOnlySet<string> codes)
    {
        var roleName = RoleName.Create(name);
        if (roleName.IsFailure)
        {
            errors.AddRange(roleName.Errors);
        }

        if ((description?.Trim().Length ?? 0) > RoleErrors.DescriptionMaxLength)
        {
            errors.Add(RoleErrors.DescriptionTooLong);
        }

        var valid = new HashSet<string>(StringComparer.Ordinal);
        foreach (var raw in permissionCodes)
        {
            var code = PermissionCode.Create(raw);
            if (code.IsSuccess)
            {
                valid.Add(code.Value.Value);
            }
            else
            {
                errors.AddRange(code.Errors);
            }
        }

        codes = valid;
        return roleName.IsSuccess ? roleName.Value : default;
    }

    private static string? Normalize(string? description) => string.IsNullOrWhiteSpace(description) ? null : description.Trim();

#pragma warning disable CS8618 // Used by EF Core only.
    private Role()
        : base(default)
    {
    }
#pragma warning restore CS8618
}

/// <summary>One permission code held by a role (a row of ROLE_PERMISSIONS).</summary>
public sealed class RolePermission
{
    internal RolePermission(string permissionCode) => PermissionCode = permissionCode;

    public string PermissionCode { get; private init; }
}

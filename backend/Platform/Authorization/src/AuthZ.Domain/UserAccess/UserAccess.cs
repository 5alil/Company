using AuthZ.Domain.Roles;
using AuthZ.Domain.UserAccess.Events;
using BB.Domain;

namespace AuthZ.Domain.UserAccess;

/// <summary>
/// Aggregate Root: what Authorization knows about one user. The profile and status are a copy fed by the Identity
/// service's <c>identity.users.v1</c> events (for user pickers); the roles are assigned by admins. A user has permissions
/// only through roles (decision D8): there are no direct permissions here.
/// </summary>
public sealed class UserAccess : AggregateRoot<UserId>
{
    private readonly List<RoleAssignment> _roles = [];

    private UserAccess(UserId id, string userName, string email, string displayName, bool isExternal, DateTime occurredAtUtc)
        : base(id)
    {
        UserName = userName;
        Email = email;
        DisplayName = displayName;
        IsExternal = isExternal;
        IsActive = true;
        RegisteredAtUtc = occurredAtUtc;
        LastEventAtUtc = occurredAtUtc;
    }

    public string UserName { get; private set; }

    public string Email { get; private set; }

    public string DisplayName { get; private set; }

    /// <summary>Created by an SSO sign-in (just-in-time) rather than by an admin.</summary>
    public bool IsExternal { get; private init; }

    /// <summary>False after <c>UserDeactivated</c>: the user's snapshot is empty whatever their roles.</summary>
    public bool IsActive { get; private set; }

    public DateTime RegisteredAtUtc { get; private init; }

    /// <summary>Time of the newest Identity event applied; older events arriving late are ignored.</summary>
    public DateTime LastEventAtUtc { get; private set; }

    /// <summary>Version of the last effective-permissions snapshot published for this user (0: none yet).</summary>
    public long PermissionsVersion { get; private set; }

    public IReadOnlyCollection<RoleAssignment> Roles => _roles.AsReadOnly();

    public IEnumerable<RoleId> RoleIds => _roles.Select(r => r.RoleId);

    /// <summary>A user created in Identity (<c>UserRegistered</c>).</summary>
    public static UserAccess Register(UserId id, string userName, string email, string displayName, bool isExternal, DateTime occurredAtUtc) =>
        new(id, Clip(userName, UserAccessErrors.UserNameMaxLength), Clip(email, UserAccessErrors.EmailMaxLength),
            Clip(displayName, UserAccessErrors.DisplayNameMaxLength), isExternal, occurredAtUtc);

    /// <summary>A newer profile from Identity. Returns false for an event older than the last one applied.</summary>
    public bool UpdateProfile(string userName, string email, string displayName, DateTime occurredAtUtc)
    {
        if (occurredAtUtc < LastEventAtUtc)
        {
            return false;
        }

        UserName = Clip(userName, UserAccessErrors.UserNameMaxLength);
        Email = Clip(email, UserAccessErrors.EmailMaxLength);
        DisplayName = Clip(displayName, UserAccessErrors.DisplayNameMaxLength);
        LastEventAtUtc = occurredAtUtc;
        return true;
    }

    /// <summary>The user was disabled in Identity. Returns true when the status changed (a new, empty snapshot is due).</summary>
    public bool Deactivate(DateTime occurredAtUtc) => SetActive(false, occurredAtUtc);

    /// <summary>The user was enabled again in Identity. Returns true when the status changed (their roles apply again).</summary>
    public bool Reactivate(DateTime occurredAtUtc) => SetActive(true, occurredAtUtc);

    public bool HasRole(RoleId roleId) => _roles.Any(r => r.RoleId == roleId);

    /// <summary>Gives the user a role. Returns false when they already have it (nothing changes).</summary>
    public bool AssignRole(RoleId roleId, Guid? assignedBy, DateTime nowUtc)
    {
        if (HasRole(roleId))
        {
            return false;
        }

        _roles.Add(new RoleAssignment(roleId, assignedBy, nowUtc));
        Raise(new RoleAssignedToUser(Id, roleId, assignedBy));
        return true;
    }

    /// <summary>Takes a role away. Returns false when the user did not have it.</summary>
    public bool RemoveRole(RoleId roleId)
    {
        var assignment = _roles.FirstOrDefault(r => r.RoleId == roleId);
        if (assignment is null)
        {
            return false;
        }

        _roles.Remove(assignment);
        Raise(new RoleRemovedFromUser(Id, roleId));
        return true;
    }

    /// <summary>
    /// Records a newly computed set of effective permissions and returns its snapshot version (one more than the last).
    /// </summary>
    public long RecordEffectivePermissions(IReadOnlyList<string> permissions)
    {
        PermissionsVersion++;
        Raise(new UserPermissionsChanged(Id, permissions, PermissionsVersion));
        return PermissionsVersion;
    }

    private bool SetActive(bool active, DateTime occurredAtUtc)
    {
        if (occurredAtUtc < LastEventAtUtc || IsActive == active)
        {
            return false;
        }

        IsActive = active;
        LastEventAtUtc = occurredAtUtc;
        return true;
    }

    private static string Clip(string? value, int maxLength)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        return trimmed.Length > maxLength ? trimmed[..maxLength] : trimmed;
    }

#pragma warning disable CS8618 // Used by EF Core only.
    private UserAccess()
        : base(default)
    {
    }
#pragma warning restore CS8618
}

/// <summary>A role held by a user (a row of USER_ROLES): who assigned it and when.</summary>
public sealed class RoleAssignment
{
    internal RoleAssignment(RoleId roleId, Guid? assignedBy, DateTime assignedAtUtc)
    {
        RoleId = roleId;
        AssignedBy = assignedBy;
        AssignedAtUtc = assignedAtUtc;
    }

    public RoleId RoleId { get; private init; }

    /// <summary>User id of the admin who assigned it; null when the service did it (seeding).</summary>
    public Guid? AssignedBy { get; private init; }

    public DateTime AssignedAtUtc { get; private init; }
}

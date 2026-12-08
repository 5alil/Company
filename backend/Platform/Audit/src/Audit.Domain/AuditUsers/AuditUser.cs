using BB.Domain;

namespace Audit.Domain.AuditUsers;

/// <summary>
/// Copy of an Identity user, kept from <c>identity.users.v1</c>: names for security events that carry only a user id, and
/// the "who" filter of the audit log. Audit records keep their own copy of the name, so this copy only affects new records.
/// </summary>
public sealed class AuditUser : AggregateRoot<AuditUserId>
{
    public const int UserNameMaxLength = 256;
    public const int DisplayNameMaxLength = 256;
    public const int EmailMaxLength = 256;

    private AuditUser(AuditUserId id, string userName, string email, string displayName, DateTime lastEventAtUtc)
        : base(id)
    {
        UserName = userName;
        Email = email;
        DisplayName = displayName;
        IsActive = true;
        LastEventAtUtc = lastEventAtUtc;
    }

    public string UserName { get; private set; }

    public string Email { get; private set; }

    public string DisplayName { get; private set; }

    public bool IsActive { get; private set; }

    /// <summary>Time of the latest event applied; an older event that arrives late does not undo a newer one.</summary>
    public DateTime LastEventAtUtc { get; private set; }

    /// <summary>The name to show for this user: the display name, or the user name when it is empty.</summary>
    public string Name => string.IsNullOrWhiteSpace(DisplayName) ? UserName : DisplayName;

    public static AuditUser Register(AuditUserId id, string userName, string email, string displayName, DateTime occurredAtUtc) =>
        new(id, Cut(userName, UserNameMaxLength), Cut(email, EmailMaxLength), Cut(displayName, DisplayNameMaxLength), occurredAtUtc);

    public void UpdateProfile(string userName, string email, string displayName, DateTime occurredAtUtc)
    {
        if (occurredAtUtc < LastEventAtUtc)
        {
            return;
        }

        UserName = Cut(userName, UserNameMaxLength);
        Email = Cut(email, EmailMaxLength);
        DisplayName = Cut(displayName, DisplayNameMaxLength);
        LastEventAtUtc = occurredAtUtc;
    }

    public void SetActive(bool isActive, DateTime occurredAtUtc)
    {
        if (occurredAtUtc < LastEventAtUtc)
        {
            return;
        }

        IsActive = isActive;
        LastEventAtUtc = occurredAtUtc;
    }

    private static string Cut(string value, int maxLength) => value.Length <= maxLength ? value : value[..maxLength];
}

using Audit.Domain.AuditRecords.Enums;

namespace Audit.Domain.AuditRecords.ValueObjects;

/// <summary>
/// Who did it. <see cref="Name"/> is copied when the record is made (the name at that moment), so a later rename does not
/// change history.
/// </summary>
public sealed record Actor(ActorType Type, Guid? UserId, string? Name)
{
    public const int NameMaxLength = 300;

    public static Actor ForUser(Guid userId, string? name) => new(ActorType.User, userId, AuditText.Cut(name, NameMaxLength));

    public static Actor ForSystem(string component) => new(ActorType.System, null, AuditText.Cut(component, NameMaxLength));

    public static Actor ForAnonymous(string? attemptedName) => new(ActorType.Anonymous, null, AuditText.Cut(attemptedName, NameMaxLength));

    public static Actor ForUnknown() => new(ActorType.Unknown, null, null);
}

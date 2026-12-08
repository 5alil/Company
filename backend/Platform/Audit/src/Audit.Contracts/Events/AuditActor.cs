namespace Audit.Contracts.Events;

/// <summary>
/// Who made a change: a signed-in user (<see cref="UserId"/> and their display name copied at that moment), or the
/// service itself (<see cref="Types.System"/>, <see cref="Name"/> = the component) when no user is behind it.
/// </summary>
public sealed record AuditActor(string Type, Guid? UserId, string? Name)
{
    public static AuditActor ForUser(Guid userId, string? name) => new(Types.User, userId, name);

    public static AuditActor ForSystem(string component) => new(Types.System, null, component);

    /// <summary>Values of <see cref="Type"/>.</summary>
    public static class Types
    {
        public const string User = nameof(User);
        public const string System = nameof(System);
    }
}

namespace Audit.Domain.AuditUsers;

/// <summary>Identity of an <see cref="AuditUser"/>: the internal user id issued by the Identity service.</summary>
public readonly record struct AuditUserId(Guid Value)
{
    public override string ToString() => Value.ToString();
}

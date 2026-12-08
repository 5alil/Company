namespace Audit.Domain.AuditRecords;

/// <summary>Identity of an <see cref="AuditRecord"/>.</summary>
public readonly record struct AuditRecordId(Guid Value)
{
    public static AuditRecordId New() => new(Guid.NewGuid());

    public override string ToString() => Value.ToString();
}

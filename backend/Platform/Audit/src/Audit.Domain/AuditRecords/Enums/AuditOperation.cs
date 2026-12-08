namespace Audit.Domain.AuditRecords.Enums;

/// <summary>What happened to an entity in a data change (the <see cref="AuditRecord.Action"/> of a data-change record).</summary>
public enum AuditOperation
{
    Created,
    Updated,
    Deleted,
}

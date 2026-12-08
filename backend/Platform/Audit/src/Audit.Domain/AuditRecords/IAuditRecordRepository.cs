namespace Audit.Domain.AuditRecords;

/// <summary>Write side of audit records. Append-only (decision A6): there is no update and no delete.</summary>
public interface IAuditRecordRepository
{
    void Add(AuditRecord record);
}

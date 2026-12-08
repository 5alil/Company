using Audit.Domain.AuditRecords;

namespace Audit.Infrastructure.Persistence.Repositories;

/// <summary>Adds audit records. There is deliberately no update or delete (decision A6).</summary>
internal sealed class AuditRecordRepository(AuditDbContext db) : IAuditRecordRepository
{
    public void Add(AuditRecord record) => db.Records.Add(record);
}

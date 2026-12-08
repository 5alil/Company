using Audit.Domain.AuditRecords;
using BB.Domain;

namespace Audit.Application.Features.AuditRecords.Queries.GetAuditRecord;

/// <summary>
/// Handles <see cref="GetAuditRecordQuery"/>. A record of a category the caller may not see is reported as not found, so
/// its existence is not revealed.
/// </summary>
public sealed class GetAuditRecordQueryHandler(IAuditRecordReadStore store)
{
    public async Task<Result<AuditRecordDto>> Handle(GetAuditRecordQuery query, CancellationToken cancellationToken)
    {
        if (query.Access.Categories.Count == 0)
        {
            return AuditErrors.NotFound;
        }

        var record = await store.GetByIdAsync(new AuditRecordId(query.Id), query.Access.Categories, cancellationToken);
        return record is null ? AuditErrors.NotFound : AuditRecordDto.From(record);
    }
}

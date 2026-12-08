using BB.Domain;

namespace Audit.Application.Features.AuditRecords.Queries.GetEntityHistory;

/// <summary>
/// Handles <see cref="GetEntityHistoryQuery"/>: every record of one entity the caller may see, oldest first, at most
/// <see cref="MaxRecords"/> (a longer history is searched page by page with the search query and <c>entityId</c>).
/// </summary>
public sealed class GetEntityHistoryQueryHandler(IAuditRecordReadStore store)
{
    public const int MaxRecords = 500;

    public async Task<Result<IReadOnlyList<AuditRecordDto>>> Handle(GetEntityHistoryQuery query, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(query.Service) || string.IsNullOrWhiteSpace(query.EntityType) || string.IsNullOrWhiteSpace(query.EntityId))
        {
            return AuditErrors.EntityKey;
        }

        if (query.Access.Categories.Count == 0)
        {
            return Result.Success<IReadOnlyList<AuditRecordDto>>([]);
        }

        var records = await store.GetEntityHistoryAsync(
            query.Service.Trim(), query.EntityType.Trim(), query.EntityId.Trim(), query.Access.Categories, MaxRecords, cancellationToken);
        return Result.Success<IReadOnlyList<AuditRecordDto>>([.. records.Select(AuditRecordDto.From)]);
    }
}

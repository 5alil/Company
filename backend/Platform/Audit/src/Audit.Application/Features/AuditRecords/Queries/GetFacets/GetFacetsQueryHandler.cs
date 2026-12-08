namespace Audit.Application.Features.AuditRecords.Queries.GetFacets;

/// <summary>Handles <see cref="GetFacetsQuery"/>: groups the distinct combinations present into the filter lists.</summary>
public sealed class GetFacetsQueryHandler(IAuditRecordReadStore store)
{
    public async Task<AuditFacetsDto> Handle(GetFacetsQuery query, CancellationToken cancellationToken)
    {
        var categories = query.Access.Categories;
        if (categories.Count == 0)
        {
            return new AuditFacetsDto([], [], []);
        }

        var rows = await store.GetFacetRowsAsync(categories, cancellationToken);
        return new AuditFacetsDto(
            [.. categories.Select(c => c.ToString())],
            [
                .. rows.GroupBy(r => r.Service, StringComparer.Ordinal)
                    .OrderBy(g => g.Key, StringComparer.Ordinal)
                    .Select(g => new AuditServiceFacetDto(
                        g.Key, [.. g.Select(r => r.EntityType).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)])),
            ],
            [
                .. rows.Select(r => new AuditActionFacetDto(r.Category.ToString(), r.Action))
                    .Distinct()
                    .OrderBy(a => a.Category, StringComparer.Ordinal)
                    .ThenBy(a => a.Action, StringComparer.Ordinal),
            ]);
    }
}

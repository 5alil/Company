namespace Audit.Application.Features.AuditRecords.Queries.GetFacets;

/// <summary>Values for the filter drop-downs of the audit log, limited to what the caller may see.</summary>
public sealed record GetFacetsQuery(AuditAccess Access);

/// <summary>Values present in the audit trail.</summary>
/// <param name="Categories">Categories the caller may see.</param>
/// <param name="Services">Each service with its entity types, by name.</param>
/// <param name="Actions">Each action with its category, by category then name.</param>
public sealed record AuditFacetsDto(
    IReadOnlyList<string> Categories,
    IReadOnlyList<AuditServiceFacetDto> Services,
    IReadOnlyList<AuditActionFacetDto> Actions);

public sealed record AuditServiceFacetDto(string Service, IReadOnlyList<string> EntityTypes);

public sealed record AuditActionFacetDto(string Category, string Action);

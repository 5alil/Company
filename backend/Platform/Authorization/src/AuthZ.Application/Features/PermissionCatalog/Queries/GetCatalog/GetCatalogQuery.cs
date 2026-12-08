namespace AuthZ.Application.Features.PermissionCatalog.Queries.GetCatalog;

/// <summary>Every service with its permissions, deprecated ones included.</summary>
/// <param name="IncludeDeprecated">False: only permissions that can still be put in a role.</param>
public sealed record GetCatalogQuery(bool IncludeDeprecated = true);

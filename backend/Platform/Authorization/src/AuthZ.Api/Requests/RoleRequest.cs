using System.ComponentModel;

namespace AuthZ.Api.Requests;

/// <summary>Body of <c>POST /roles</c> and <c>PUT /roles/{id}</c>.</summary>
[Description("A role: a named set of permissions from the catalog.")]
public sealed record RoleRequest(
    [property: Description("1-100 characters, unique (case-insensitive).")] string? Name,
    [property: Description("Optional, up to 500 characters.")] string? Description,
    [property: Description("Permission codes from GET /catalog (not deprecated), e.g. `Sales.Customers.View`. "
        + "On update, a deprecated code the role already holds may stay.")] IReadOnlyList<string>? Permissions,
    [property: Description("Update only: the `version` of the record as it was read. A different current version answers 409 (someone else saved in between).")] long? Version = null);

using System.ComponentModel;

namespace Sales.Api.Requests;

/// <summary>Body of the create and update customer requests.</summary>
[Description("Customer data for create and update.")]
public sealed record CustomerRequest(
    [property: Description("Full name, 1-200 characters.")] string Name,
    [property: Description("Email address; stored lower-case, unique across customers.")] string Email,
    [property: Description("Phone: digits, spaces, '+', '-' and parentheses, 5-30 characters.")] string Phone,
    [property: Description("Optional default warehouse: an id from GET /warehouses (Sales' copy of Inventory's warehouses).")]
    Guid? DefaultWarehouseId = null,
    [property: Description("Update only: the `version` of the record as it was read. A different current version answers 409 (someone else saved in between).")] long? Version = null);

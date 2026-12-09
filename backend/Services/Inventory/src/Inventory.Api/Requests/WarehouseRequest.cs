using System.ComponentModel;

namespace Inventory.Api.Requests;

/// <summary>Body of the create and update warehouse requests.</summary>
[Description("Warehouse data for create and update.")]
public sealed record WarehouseRequest(
    [property: Description("Business code, e.g. WH-CAI-01: 2-20 letters, digits or '-'. Stored upper-case, unique.")] string Code,
    [property: Description("Display name, 1-200 characters.")] string Name,
    [property: Description("Address or area, 1-200 characters.")] string Location,
    [property: Description("Update only: the `version` of the record as it was read. A different current version answers 409 (someone else saved in between).")] long? Version = null);

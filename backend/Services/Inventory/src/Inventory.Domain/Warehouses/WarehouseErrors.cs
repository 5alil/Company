using BB.Domain;

namespace Inventory.Domain.Warehouses;

/// <summary>Domain errors of the Warehouses aggregate.</summary>
public static class WarehouseErrors
{
    public const int CodeMaxLength = 20;
    public const int NameMaxLength = 200;
    public const int LocationMaxLength = 200;

    public static readonly Error CodeRequired = Error.Validation("Warehouse.Code.Required", "Code is required.", "Code");

    public static readonly Error CodeInvalid = Error.Validation(
        "Warehouse.Code.Invalid", $"Code must be 2-{CodeMaxLength} characters: letters, digits and '-'.", "Code");

    public static readonly Error NameRequired = Error.Validation("Warehouse.Name.Required", "Name is required.", "Name");

    public static readonly Error NameTooLong = Error.Validation("Warehouse.Name.TooLong", $"Name must be at most {NameMaxLength} characters.", "Name");

    public static readonly Error LocationRequired = Error.Validation("Warehouse.Location.Required", "Location is required.", "Location");

    public static readonly Error LocationTooLong = Error.Validation(
        "Warehouse.Location.TooLong", $"Location must be at most {LocationMaxLength} characters.", "Location");

    public static readonly Error CodeTaken = Error.Conflict("Warehouse.Code.Taken", "Another warehouse already uses this code.", "Code");

    public static Error NotFound(WarehouseId id) => Error.NotFound("Warehouse.NotFound", $"Warehouse '{id}' was not found.");
}

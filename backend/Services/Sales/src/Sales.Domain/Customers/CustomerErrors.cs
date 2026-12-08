using BB.Domain;

namespace Sales.Domain.Customers;

/// <summary>Domain errors of the Customers aggregate.</summary>
public static class CustomerErrors
{
    public const int NameMaxLength = 200;
    public const int PhoneMaxLength = 30;

    public static readonly Error NameRequired = Error.Validation("Customer.Name.Required", "Name is required.", "Name");

    public static readonly Error NameTooLong = Error.Validation("Customer.Name.TooLong", $"Name must be at most {NameMaxLength} characters.", "Name");

    public static readonly Error PhoneRequired = Error.Validation("Customer.Phone.Required", "Phone is required.", "Phone");

    public static readonly Error PhoneInvalid = Error.Validation("Customer.Phone.Invalid", "Phone may contain only digits, spaces, '+', '-' and parentheses.", "Phone");

    public static readonly Error DefaultWarehouseUnknown = Error.Validation(
        "Customer.DefaultWarehouse.Unknown", "Pick a warehouse from the list (it may have been deleted in Inventory).", "DefaultWarehouseId");

    public static readonly Error EmailTaken = Error.Conflict("Customer.Email.Taken", "Another customer already uses this email.", "Email");

    public static Error NotFound(CustomerId id) => Error.NotFound("Customer.NotFound", $"Customer '{id}' was not found.");
}

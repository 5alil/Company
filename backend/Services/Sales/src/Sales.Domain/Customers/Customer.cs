using System.Text.RegularExpressions;
using BB.Domain;
using Sales.Domain.Shared.ValueObjects;
using Sales.Domain.Warehouses;

namespace Sales.Domain.Customers;

/// <summary>Aggregate Root of the Customers aggregate. Orders reference a customer by <see cref="CustomerId"/>.</summary>
public sealed partial class Customer : AggregateRoot<CustomerId>, IVersioned
{
    private Customer(CustomerId id, string name, Email email, string phone, WarehouseId? defaultWarehouseId, DateTime createdAtUtc)
        : base(id)
    {
        Name = name;
        Email = email;
        Phone = phone;
        DefaultWarehouseId = defaultWarehouseId;
        CreatedAtUtc = createdAtUtc;
    }

    public string Name { get; private set; }

    public Email Email { get; private set; }

    public string Phone { get; private set; }

    /// <summary>Warehouse this customer's orders ship from by default (optional). One of Sales' warehouse copies.</summary>
    public WarehouseId? DefaultWarehouseId { get; private set; }

    public DateTime CreatedAtUtc { get; private init; }

    public DateTime? UpdatedAtUtc { get; private set; }

    /// <summary>Optimistic-concurrency version (round-2 B-01): 1 when created, +1 with every change a user makes.</summary>
    public long Version { get; private set; } = 1;

    /// <param name="defaultWarehouseId">Must be an active warehouse; the use case checks that (it needs the repository).</param>
    public static Result<Customer> Create(string? name, string? email, string? phone, WarehouseId? defaultWarehouseId, DateTime nowUtc)
    {
        var validated = Validate(name, email, phone);
        if (validated.IsFailure)
        {
            return Result.Failure<Customer>([.. validated.Errors]);
        }

        var (validName, validEmail, validPhone) = validated.Value;
        return new Customer(CustomerId.New(), validName, validEmail, validPhone, defaultWarehouseId, nowUtc);
    }

    public Result Update(string? name, string? email, string? phone, WarehouseId? defaultWarehouseId, DateTime nowUtc)
    {
        var validated = Validate(name, email, phone);
        if (validated.IsFailure)
        {
            return Result.Failure([.. validated.Errors]);
        }

        (Name, Email, Phone) = validated.Value;
        DefaultWarehouseId = defaultWarehouseId;
        UpdatedAtUtc = nowUtc;
        Version++;
        return Result.Success();
    }

    private static Result<(string Name, Email Email, string Phone)> Validate(string? name, string? email, string? phone)
    {
        var errors = new List<Error>();

        var trimmedName = name?.Trim() ?? string.Empty;
        if (trimmedName.Length == 0)
        {
            errors.Add(CustomerErrors.NameRequired);
        }
        else if (trimmedName.Length > CustomerErrors.NameMaxLength)
        {
            errors.Add(CustomerErrors.NameTooLong);
        }

        var emailResult = Email.Create(email);
        errors.AddRange(emailResult.Errors);

        var trimmedPhone = phone?.Trim() ?? string.Empty;
        if (trimmedPhone.Length == 0)
        {
            errors.Add(CustomerErrors.PhoneRequired);
        }
        else if (trimmedPhone.Length > CustomerErrors.PhoneMaxLength || !PhonePattern().IsMatch(trimmedPhone))
        {
            errors.Add(CustomerErrors.PhoneInvalid);
        }

        return errors.Count > 0
            ? Result.Failure<(string, Email, string)>([.. errors])
            : Result.Success((trimmedName, emailResult.Value, trimmedPhone));
    }

    [GeneratedRegex(@"^\+?[0-9 ()\-]{5,}$")]
    private static partial Regex PhonePattern();

#pragma warning disable CS8618 // Used by EF Core only.
    private Customer()
        : base(default)
    {
    }
#pragma warning restore CS8618
}

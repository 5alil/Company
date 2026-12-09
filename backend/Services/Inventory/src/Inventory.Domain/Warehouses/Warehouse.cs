using System.Text.RegularExpressions;
using BB.Domain;

namespace Inventory.Domain.Warehouses;

/// <summary>Aggregate Root of the Warehouses aggregate: a physical place that holds stock, identified by a unique business code.</summary>
public sealed partial class Warehouse : AggregateRoot<WarehouseId>, IVersioned
{
    private Warehouse(WarehouseId id, string code, string name, string location, DateTime createdAtUtc)
        : base(id)
    {
        Code = code;
        Name = name;
        Location = location;
        CreatedAtUtc = createdAtUtc;
    }

    /// <summary>Business code, stored upper-case (e.g. <c>WH-CAI-01</c>). Unique across warehouses.</summary>
    public string Code { get; private set; }

    public string Name { get; private set; }

    public string Location { get; private set; }

    public DateTime CreatedAtUtc { get; private init; }

    public DateTime? UpdatedAtUtc { get; private set; }

    /// <summary>Optimistic-concurrency version (round-2 B-01): 1 when created, +1 with every change a user makes.</summary>
    public long Version { get; private set; } = 1;

    public static Result<Warehouse> Create(string? code, string? name, string? location, DateTime nowUtc)
    {
        var validated = Validate(code, name, location);
        if (validated.IsFailure)
        {
            return Result.Failure<Warehouse>([.. validated.Errors]);
        }

        var (validCode, validName, validLocation) = validated.Value;
        return new Warehouse(WarehouseId.New(), validCode, validName, validLocation, nowUtc);
    }

    public Result Update(string? code, string? name, string? location, DateTime nowUtc)
    {
        var validated = Validate(code, name, location);
        if (validated.IsFailure)
        {
            return Result.Failure([.. validated.Errors]);
        }

        (Code, Name, Location) = validated.Value;
        UpdatedAtUtc = nowUtc;
        Version++;
        return Result.Success();
    }

    private static Result<(string Code, string Name, string Location)> Validate(string? code, string? name, string? location)
    {
        var errors = new List<Error>();

        var normalizedCode = code?.Trim().ToUpperInvariant() ?? string.Empty;
        if (normalizedCode.Length == 0)
        {
            errors.Add(WarehouseErrors.CodeRequired);
        }
        else if (normalizedCode.Length > WarehouseErrors.CodeMaxLength || !CodePattern().IsMatch(normalizedCode))
        {
            errors.Add(WarehouseErrors.CodeInvalid);
        }

        var trimmedName = name?.Trim() ?? string.Empty;
        if (trimmedName.Length == 0)
        {
            errors.Add(WarehouseErrors.NameRequired);
        }
        else if (trimmedName.Length > WarehouseErrors.NameMaxLength)
        {
            errors.Add(WarehouseErrors.NameTooLong);
        }

        var trimmedLocation = location?.Trim() ?? string.Empty;
        if (trimmedLocation.Length == 0)
        {
            errors.Add(WarehouseErrors.LocationRequired);
        }
        else if (trimmedLocation.Length > WarehouseErrors.LocationMaxLength)
        {
            errors.Add(WarehouseErrors.LocationTooLong);
        }

        return errors.Count > 0
            ? Result.Failure<(string, string, string)>([.. errors])
            : Result.Success((normalizedCode, trimmedName, trimmedLocation));
    }

    [GeneratedRegex("^[A-Z0-9][A-Z0-9-]+$")]
    private static partial Regex CodePattern();

#pragma warning disable CS8618 // Used by EF Core only.
    private Warehouse()
        : base(default)
    {
    }
#pragma warning restore CS8618
}

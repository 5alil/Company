using System.Text.RegularExpressions;
using BB.Domain;

namespace AuthZ.Domain.PermissionCatalog.ValueObjects;

/// <summary>
/// Value object: a permission code <c>Module.Resource.Action</c> (three PascalCase segments, e.g. <c>Sales.Customers.View</c>).
/// Compared ordinally: codes are written exactly the same everywhere (services, roles, snapshots, frontend).
/// </summary>
public readonly partial record struct PermissionCode
{
    public const int MaxLength = 150;

    private PermissionCode(string value) => Value = value;

    public string Value { get; }

    /// <summary>The first segment, e.g. <c>Sales</c>: the service that declares and enforces the permission.</summary>
    public string Module => Value[..Value.IndexOf('.', StringComparison.Ordinal)];

    public static Result<PermissionCode> Create(string? value)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        return trimmed.Length is > 0 and <= MaxLength && Pattern().IsMatch(trimmed)
            ? new PermissionCode(trimmed)
            : PermissionCatalogErrors.CodeInvalid(trimmed);
    }

    public override string ToString() => Value;

    [GeneratedRegex("^[A-Z][A-Za-z0-9]*\\.[A-Z][A-Za-z0-9]*\\.[A-Z][A-Za-z0-9]*$")]
    private static partial Regex Pattern();
}

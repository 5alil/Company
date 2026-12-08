using BB.Domain;

namespace AuthZ.Domain.Roles.ValueObjects;

/// <summary>Value object: the name of a role, trimmed. Unique without regard to case (<see cref="Normalized"/>).</summary>
public readonly record struct RoleName
{
    public const int MaxLength = 100;

    private RoleName(string value) => Value = value;

    public string Value { get; }

    /// <summary>Upper-case form used to check uniqueness.</summary>
    public string Normalized => Normalize(Value);

    public static string Normalize(string? name) => name?.Trim().ToUpperInvariant() ?? string.Empty;

    public static Result<RoleName> Create(string? value)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            return RoleErrors.NameRequired;
        }

        return trimmed.Length > MaxLength ? RoleErrors.NameTooLong : new RoleName(trimmed);
    }

    public override string ToString() => Value;
}

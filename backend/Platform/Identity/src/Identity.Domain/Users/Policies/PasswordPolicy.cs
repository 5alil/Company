using BB.Domain;

namespace Identity.Domain.Users.Policies;

/// <summary>Rules a new local password must follow. Values come from configuration (<c>Identity:PasswordPolicy</c>).</summary>
public sealed record PasswordPolicy
{
    public int MinLength { get; init; } = 10;

    public int MaxLength { get; init; } = 128;

    public bool RequireUppercase { get; init; } = true;

    public bool RequireLowercase { get; init; } = true;

    public bool RequireDigit { get; init; } = true;

    public bool RequireNonAlphanumeric { get; init; }

    /// <summary>Checks <paramref name="password"/>. Errors are reported on <paramref name="field"/> (the request property).</summary>
    public Result Validate(string? password, string field)
    {
        password ??= string.Empty;
        var errors = new List<Error>();

        if (password.Length < MinLength)
        {
            errors.Add(UserErrors.PasswordTooShort(MinLength, field));
        }
        else if (password.Length > MaxLength)
        {
            errors.Add(UserErrors.PasswordTooLong(MaxLength, field));
        }

        if (RequireUppercase && !password.Any(char.IsUpper))
        {
            errors.Add(UserErrors.PasswordNeedsUppercase(field));
        }

        if (RequireLowercase && !password.Any(char.IsLower))
        {
            errors.Add(UserErrors.PasswordNeedsLowercase(field));
        }

        if (RequireDigit && !password.Any(char.IsDigit))
        {
            errors.Add(UserErrors.PasswordNeedsDigit(field));
        }

        if (RequireNonAlphanumeric && password.All(char.IsLetterOrDigit))
        {
            errors.Add(UserErrors.PasswordNeedsSymbol(field));
        }

        return errors.Count == 0 ? Result.Success() : Result.Failure([.. errors]);
    }
}

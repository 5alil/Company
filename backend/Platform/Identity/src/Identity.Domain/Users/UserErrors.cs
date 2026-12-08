using BB.Domain;

namespace Identity.Domain.Users;

/// <summary>Domain errors of the Users aggregate.</summary>
public static class UserErrors
{
    public const int UserNameMinLength = 3;
    public const int UserNameMaxLength = 64;
    public const int EmailMaxLength = 254;
    public const int DisplayNameMaxLength = 200;
    public const int ProviderMaxLength = 100;
    public const int SubjectMaxLength = 400;

    public static readonly Error UserNameRequired = Error.Validation("User.UserName.Required", "User name is required.", "UserName");

    public static readonly Error UserNameInvalid = Error.Validation(
        "User.UserName.Invalid",
        $"User name must be {UserNameMinLength}-{UserNameMaxLength} characters: letters, digits, '.', '_', '-' or '@', starting with a letter or digit.",
        "UserName");

    public static readonly Error EmailRequired = Error.Validation("User.Email.Required", "Email is required.", "Email");

    public static readonly Error EmailInvalid = Error.Validation("User.Email.Invalid", "Email is not a valid address.", "Email");

    public static readonly Error DisplayNameRequired = Error.Validation("User.DisplayName.Required", "Display name is required.", "DisplayName");

    public static readonly Error DisplayNameTooLong = Error.Validation(
        "User.DisplayName.TooLong", $"Display name must be at most {DisplayNameMaxLength} characters.", "DisplayName");

    public static readonly Error UserNameTaken = Error.Conflict("User.UserName.Taken", "Another user already uses this user name.", "UserName");

    public static readonly Error EmailTaken = Error.Conflict("User.Email.Taken", "Another user already uses this email.", "Email");

    public static readonly Error NoLocalPassword = Error.Validation(
        "User.Password.NotLocal", "This user signs in through SSO and has no local password.");

    public static readonly Error ExternalLoginInvalid = Error.Validation(
        "User.ExternalLogin.Invalid", $"Provider (1-{ProviderMaxLength}) and subject (1-{SubjectMaxLength}) are required.");

    public static readonly Error ExternalLoginAlreadyLinked = Error.Conflict(
        "User.ExternalLogin.AlreadyLinked", "This external account is already linked to the user.");

    public static Error PasswordTooShort(int min, string field) =>
        Error.Validation("User.Password.TooShort", $"Password must be at least {min} characters.", field);

    public static Error PasswordTooLong(int max, string field) =>
        Error.Validation("User.Password.TooLong", $"Password must be at most {max} characters.", field);

    public static Error PasswordNeedsUppercase(string field) =>
        Error.Validation("User.Password.Uppercase", "Password must contain an upper-case letter.", field);

    public static Error PasswordNeedsLowercase(string field) =>
        Error.Validation("User.Password.Lowercase", "Password must contain a lower-case letter.", field);

    public static Error PasswordNeedsDigit(string field) =>
        Error.Validation("User.Password.Digit", "Password must contain a digit.", field);

    public static Error PasswordNeedsSymbol(string field) =>
        Error.Validation("User.Password.Symbol", "Password must contain a character that is not a letter or digit.", field);

    public static Error NotFound(UserId id) => Error.NotFound("User.NotFound", $"User '{id}' was not found.");
}

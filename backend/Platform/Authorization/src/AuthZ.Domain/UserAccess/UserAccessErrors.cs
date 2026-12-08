using BB.Domain;

namespace AuthZ.Domain.UserAccess;

/// <summary>Domain errors of the UserAccess aggregate.</summary>
public static class UserAccessErrors
{
    public const int UserNameMaxLength = 100;
    public const int EmailMaxLength = 254;
    public const int DisplayNameMaxLength = 200;

    public static Error NotFound(UserId id) => Error.NotFound(
        "user.not_found", $"User '{id}' is not known to Authorization (yet): users arrive from the Identity service.");

    public static readonly Error LastAdministrator = Error.Conflict(
        "user.last_administrator", "At least one active user must keep the Platform Administrator role.");
}

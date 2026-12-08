using BB.Domain;

namespace AuthZ.Domain.Roles.Rules;

/// <summary>
/// Business rule: role names are unique without regard to case, so the admin console never shows two roles that look
/// the same. The caller looks the name up (<see cref="IRoleRepository.NameExistsAsync"/>) and passes the answer.
/// </summary>
public static class RoleNameMustBeUnique
{
    public static Result Check(bool nameAlreadyUsed) =>
        nameAlreadyUsed ? Result.Failure(RoleErrors.NameAlreadyUsed) : Result.Success();
}

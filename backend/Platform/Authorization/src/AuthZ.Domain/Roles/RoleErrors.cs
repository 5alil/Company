using AuthZ.Domain.Roles.ValueObjects;
using BB.Domain;

namespace AuthZ.Domain.Roles;

/// <summary>Domain errors of the Roles aggregate.</summary>
public static class RoleErrors
{
    public const int DescriptionMaxLength = 500;

    public static readonly Error NameRequired = Error.Validation("role.name_required", "The role name is required.", "name");

    public static readonly Error NameTooLong = Error.Validation(
        "role.name_too_long", $"The role name can be at most {RoleName.MaxLength} characters.", "name");

    public static readonly Error NameAlreadyUsed = Error.Conflict("role.name_already_used", "Another role already has this name.", "name");

    public static readonly Error DescriptionTooLong = Error.Validation(
        "role.description_too_long", $"The description can be at most {DescriptionMaxLength} characters.", "description");

    public static readonly Error SystemRoleReadOnly = Error.Conflict(
        "role.system_read_only", "A system role cannot be changed or deleted. Create another role instead.");

    public static Error NotFound(RoleId id) => Error.NotFound("role.not_found", $"Role '{id}' was not found.");

    public static Error PermissionUnknown(string code) => Error.Validation(
        "role.permission_unknown", $"'{code}' is not in the permission catalog, or it is deprecated.", "permissions");
}

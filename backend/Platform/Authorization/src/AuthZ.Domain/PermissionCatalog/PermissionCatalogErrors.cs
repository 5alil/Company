using BB.Domain;

namespace AuthZ.Domain.PermissionCatalog;

/// <summary>Domain errors of the PermissionCatalog aggregate (a service's manifest that cannot be applied).</summary>
public static class PermissionCatalogErrors
{
    public const int ServiceMaxLength = 50;
    public const int DisplayNameMaxLength = 200;
    public const int DescriptionMaxLength = 1000;
    public const int VersionMaxLength = 100;

    public static readonly Error ServiceInvalid = Error.Validation(
        "catalog.service_invalid", $"The service name must be one PascalCase word of at most {ServiceMaxLength} characters.", "service");

    public static readonly Error VersionInvalid = Error.Validation(
        "catalog.version_invalid", $"The manifest version is required (at most {VersionMaxLength} characters).", "version");

    public static Error CodeInvalid(string code) => Error.Validation(
        "permission.code_invalid", $"'{code}' is not a permission code (Module.Resource.Action, PascalCase).", "permissions");

    public static Error CodeOfOtherService(string code, string service) => Error.Validation(
        "permission.code_of_other_service", $"'{code}' does not belong to service '{service}' (it must start with '{service}.').", "permissions");

    public static Error CodeDuplicated(string code) => Error.Validation(
        "permission.code_duplicated", $"'{code}' is declared more than once.", "permissions");

    public static Error DisplayNamesInvalid(string code) => Error.Validation(
        "permission.display_names_invalid",
        $"'{code}' needs an English and an Arabic display name of at most {DisplayNameMaxLength} characters.", "permissions");

    public static Error DescriptionTooLong(string code) => Error.Validation(
        "permission.description_too_long", $"The descriptions of '{code}' can be at most {DescriptionMaxLength} characters.", "permissions");
}

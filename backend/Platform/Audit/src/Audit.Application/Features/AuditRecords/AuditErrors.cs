using BB.Domain;

namespace Audit.Application.Features.AuditRecords;

/// <summary>Errors of the audit queries.</summary>
public static class AuditErrors
{
    public const int MaxPageSize = 100;

    public static readonly Error PageSize = Error.Validation(
        "Audit.PageSize", $"pageSize must be between 1 and {MaxPageSize}.", "pageSize");

    public static readonly Error Range = Error.Validation(
        "Audit.Range", "'from' must be before 'to'.", "from");

    public static readonly Error Cursor = Error.Validation(
        "Audit.Cursor", "The cursor is not valid. Start again without it.", "cursor");

    public static Error Category(string value) => Error.Validation(
        "Audit.Category", $"Unknown category '{value}'. Use DataChange or Security.", "category");

    public static readonly Error EntityKey = Error.Validation(
        "Audit.EntityKey", "service, entityType and entityId are required.", "entityId");

    public static readonly Error NotFound = Error.NotFound("Audit.NotFound", "No audit record with this id.");
}

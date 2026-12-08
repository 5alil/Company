namespace Audit.Domain.AuditRecords.ValueObjects;

/// <summary>
/// The record the action was about: its type in its service (<c>Customer</c>, <c>User</c>), its id, and a readable label
/// (a customer's name, a user name). <see cref="Id"/> is null only when the target does not exist (a sign-in attempt with
/// an unknown user name).
/// </summary>
public sealed record EntityReference(string Type, string? Id, string? Label)
{
    public const int TypeMaxLength = 100;
    public const int IdMaxLength = 200;
    public const int LabelMaxLength = 300;

    public static EntityReference Create(string type, string? id, string? label) =>
        new(AuditText.Cut(type, TypeMaxLength) ?? string.Empty, AuditText.Cut(id, IdMaxLength), AuditText.Cut(label, LabelMaxLength));
}

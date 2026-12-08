using Audit.Domain.AuditRecords;

namespace Audit.Application.Features.AuditRecords;

/// <summary>One audit record as the API returns it.</summary>
/// <param name="Category"><c>DataChange</c> or <c>Security</c>.</param>
/// <param name="Action"><c>Created</c>, <c>Updated</c>, <c>Deleted</c>, or a security event (<c>SignInFailed</c>, ...).</param>
/// <param name="EntityId">Null only for a sign-in attempt with an unknown user name.</param>
/// <param name="Changes">Data changes: property old → new. Empty for security events.</param>
/// <param name="Details">Security events: reason, method, session id, locked until, ... Empty for data changes.</param>
public sealed record AuditRecordDto(
    Guid Id,
    string Category,
    string Service,
    string Action,
    string EntityType,
    string? EntityId,
    string? EntityLabel,
    AuditActorDto Actor,
    string? CorrelationId,
    DateTime OccurredAtUtc,
    IReadOnlyList<AuditPropertyChangeDto> Changes,
    IReadOnlyDictionary<string, string?> Details)
{
    public static AuditRecordDto From(AuditRecord record) => new(
        record.Id.Value,
        record.Category.ToString(),
        record.Service,
        record.Action,
        record.Entity.Type,
        record.Entity.Id,
        record.Entity.Label,
        new AuditActorDto(record.Actor.Type.ToString(), record.Actor.UserId, record.Actor.Name),
        record.CorrelationId,
        record.OccurredAtUtc,
        [.. record.Changes.Select(c => new AuditPropertyChangeDto(c.Property, c.OldValue, c.NewValue))],
        record.Details);
}

/// <summary>Who did it.</summary>
/// <param name="Type"><c>User</c>, <c>System</c>, <c>Anonymous</c> (unknown user name) or <c>Unknown</c> (a person the event does not name).</param>
/// <param name="Name">Name at the time of the action: user's display name, component name, or the attempted user name.</param>
public sealed record AuditActorDto(string Type, Guid? UserId, string? Name);

/// <summary>One property of a data change.</summary>
public sealed record AuditPropertyChangeDto(string Property, string? OldValue, string? NewValue);

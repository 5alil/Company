using Audit.Application.Abstractions;
using Audit.Contracts.Events;
using Audit.Domain.AuditRecords;
using Audit.Domain.AuditRecords.Enums;
using Audit.Domain.AuditRecords.ValueObjects;

namespace Audit.Application.IntegrationEventHandlers;

/// <summary>
/// Stores a data change recorded by a service (<c>audit.entries.v1</c>, written by <c>Platform.Audit.Client</c>) as an
/// audit record of category <c>DataChange</c>, under the entry's own id. Does not save: the consumer saves once, with its
/// inbox row (a redelivered message is skipped there).
/// </summary>
public sealed class AuditEntryReceivedHandler(IAuditRecordRepository records, IClock clock)
{
    /// <returns>False when the entry cannot be stored as is (unknown operation); it is then skipped.</returns>
    public bool Handle(AuditEntryRecorded e)
    {
        if (!Enum.TryParse<AuditOperation>(e.Operation, ignoreCase: false, out var operation) || !Enum.IsDefined(operation))
        {
            return false;
        }

        var actor = e.Actor switch
        {
            { Type: AuditActor.Types.User, UserId: { } userId } => Actor.ForUser(userId, e.Actor.Name),
            { Type: AuditActor.Types.System } => Actor.ForSystem(e.Actor.Name ?? e.Service),
            _ => Actor.ForUnknown(),
        };

        records.Add(AuditRecord.RecordDataChange(
            new AuditRecordId(e.EntryId),
            e.Service,
            operation,
            EntityReference.Create(e.EntityType, e.EntityId, e.EntityLabel),
            actor,
            [.. (e.Changes ?? []).Select(c => PropertyChange.Create(c.Property, c.OldValue, c.NewValue))],
            DateTime.SpecifyKind(e.OccurredAtUtc, DateTimeKind.Utc),
            clock.UtcNow,
            e.CorrelationId));
        return true;
    }
}

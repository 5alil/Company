using Audit.Application.Features.AuditRecords;
using Audit.Application.Features.AuditRecords.Queries.GetEntityHistory;
using Audit.Application.IntegrationEventHandlers;
using Audit.Contracts.Events;
using Audit.Domain.AuditRecords.Enums;

namespace Audit.Application.Tests;

/// <summary><see cref="AuditEntryReceivedHandler"/>: the services' data changes become <c>DataChange</c> records.</summary>
public class DataChangeTests
{
    private static readonly Guid MonaId = Guid.Parse("0f0c8b0e-34f1-4f0e-9a55-3c1a3e6f2b10");

    private readonly Fakes _f = new();

    private AuditEntryReceivedHandler Handler() => new(_f.Records, _f.Clock);

    [Fact]
    public void An_update_is_stored_with_its_changes_the_editor_and_the_request()
    {
        var entry = Entry(AuditOperations.Updated, AuditActor.ForUser(MonaId, "Mona Admin"),
            [new AuditPropertyChange("Phone", "+966 11 000 0000", "+966 50 123 4567")]);
        _f.Clock.UtcNow = Fakes.T0.AddSeconds(1);

        Assert.True(Handler().Handle(entry));

        var record = Assert.Single(_f.Records.All);
        Assert.Equal(entry.EntryId, record.Id.Value);
        Assert.Equal(AuditCategory.DataChange, record.Category);
        Assert.Equal(("Sales", "Updated"), (record.Service, record.Action));
        Assert.Equal(("Customer", "c-1", "Al Noor Trading"), (record.Entity.Type, record.Entity.Id, record.Entity.Label));
        Assert.Equal((ActorType.User, MonaId, "Mona Admin"), (record.Actor.Type, record.Actor.UserId, record.Actor.Name));
        var change = Assert.Single(record.Changes);
        Assert.Equal(("Phone", "+966 11 000 0000", "+966 50 123 4567"), (change.Property, change.OldValue, change.NewValue));
        Assert.Equal("trace-1", record.CorrelationId);
        Assert.Equal(Fakes.T0, record.OccurredAtUtc);
        Assert.Equal(Fakes.T0.AddSeconds(1), record.ReceivedAtUtc);
        Assert.Empty(record.Details);
    }

    [Fact]
    public void A_change_made_by_the_service_itself_has_a_system_actor()
    {
        Assert.True(Handler().Handle(Entry(AuditOperations.Created, AuditActor.ForSystem("Authorization"), [])));

        var record = Assert.Single(_f.Records.All);
        Assert.Equal((ActorType.System, (Guid?)null, "Authorization"), (record.Actor.Type, record.Actor.UserId, record.Actor.Name));
    }

    [Fact]
    public void An_unknown_operation_is_not_stored()
    {
        Assert.False(Handler().Handle(Entry("Merged", AuditActor.ForSystem("Sales"), [])));
        Assert.Empty(_f.Records.All);
    }

    [Fact]
    public async Task Stored_changes_appear_in_the_history_of_the_record()
    {
        var handler = Handler();
        handler.Handle(Entry(AuditOperations.Created, AuditActor.ForUser(MonaId, "Mona Admin"), [new("Phone", null, "1")]));
        handler.Handle(Entry(AuditOperations.Updated, AuditActor.ForUser(MonaId, "Mona Admin"), [new("Phone", "1", "2")], Fakes.T0.AddMinutes(1)));

        var history = await new GetEntityHistoryQueryHandler(_f.Records)
            .Handle(new GetEntityHistoryQuery(new AuditAccess(DataChanges: true, SecurityEvents: false), "Sales", "Customer", "c-1"), default);

        Assert.Equal(["Created", "Updated"], history.Value.Select(r => r.Action));
    }

    private static AuditEntryRecorded Entry(string operation, AuditActor actor, IReadOnlyList<AuditPropertyChange> changes, DateTime? at = null) =>
        new(Guid.NewGuid(), "Sales", "Customer", "c-1", "Al Noor Trading", operation, changes, actor, "trace-1", at ?? Fakes.T0);
}

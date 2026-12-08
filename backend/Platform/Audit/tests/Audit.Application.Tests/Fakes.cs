using Audit.Application.Abstractions;
using Audit.Application.Features.AuditRecords.Queries;
using Audit.Application.Features.AuditUsers.Queries;
using Audit.Application.Features.AuditUsers.Queries.ListAuditUsers;
using Audit.Domain.AuditRecords;
using Audit.Domain.AuditRecords.Enums;
using Audit.Domain.AuditRecords.ValueObjects;
using Audit.Domain.AuditUsers;

namespace Audit.Application.Tests;

/// <summary>In-memory ports for the Audit use cases. The read store applies the same filters and order as the Oracle one.</summary>
internal sealed class Fakes
{
    public static readonly DateTime T0 = new(2026, 12, 8, 9, 0, 0, DateTimeKind.Utc);

    public FakeClock Clock { get; } = new();

    public InMemoryRecords Records { get; } = new();

    public InMemoryUsers Users { get; } = new();

    public AuditUser AddUser(string userName, string displayName)
    {
        var user = AuditUser.Register(new AuditUserId(Guid.NewGuid()), userName, userName + "@company.local", displayName, T0);
        Users.Add(user);
        return user;
    }

    public AuditRecord AddSecurity(string action, DateTime occurredAtUtc, Guid? userId = null, string userName = "ahmed")
    {
        var record = AuditRecord.RecordSecurityEvent("Identity", action,
            EntityReference.Create("User", userId?.ToString(), userName),
            userId is { } id ? Actor.ForUser(id, userName) : Actor.ForAnonymous(userName),
            new Dictionary<string, string?>(), occurredAtUtc, occurredAtUtc);
        Records.Add(record);
        return record;
    }

    public AuditRecord AddDataChange(string service, string entityType, string entityId, DateTime occurredAtUtc, Guid? actorId = null)
    {
        var record = AuditRecord.RecordDataChange(AuditRecordId.New(), service, AuditOperation.Updated,
            EntityReference.Create(entityType, entityId, "Label " + entityId), Actor.ForUser(actorId ?? Guid.NewGuid(), "Mona"),
            [PropertyChange.Create("Phone", "1", "2")], occurredAtUtc, occurredAtUtc);
        Records.Add(record);
        return record;
    }
}

internal sealed class FakeClock : IClock
{
    public DateTime UtcNow { get; set; } = Fakes.T0;
}

internal sealed class InMemoryRecords : IAuditRecordRepository, IAuditRecordReadStore
{
    private readonly List<(AuditRecord Record, long Position)> _rows = [];

    public IReadOnlyList<AuditRecord> All => [.. _rows.Select(r => r.Record)];

    public AuditSearchCriteria? LastCriteria { get; private set; }

    public void Add(AuditRecord record) => _rows.Add((record, _rows.Count + 1));

    public Task<IReadOnlyList<AuditRecordRow>> SearchAsync(AuditSearchCriteria c, CancellationToken cancellationToken)
    {
        LastCriteria = c;
        var rows = _rows.Where(r =>
                c.Categories.Contains(r.Record.Category)
                && (c.Service is null || r.Record.Service == c.Service)
                && (c.EntityType is null || r.Record.Entity.Type == c.EntityType)
                && (c.EntityId is null || r.Record.Entity.Id == c.EntityId)
                && (c.Action is null || r.Record.Action == c.Action)
                && (c.ActorId is null || r.Record.Actor.UserId == c.ActorId)
                && (c.CorrelationId is null || r.Record.CorrelationId == c.CorrelationId)
                && (c.FromUtc is null || r.Record.OccurredAtUtc >= c.FromUtc)
                && (c.ToUtc is null || r.Record.OccurredAtUtc <= c.ToUtc)
                && (c.Text is null || Contains(r.Record.Entity.Label, c.Text) || Contains(r.Record.Entity.Id, c.Text) || Contains(r.Record.Actor.Name, c.Text))
                && (c.After is null || r.Record.OccurredAtUtc < c.After.OccurredAtUtc
                    || (r.Record.OccurredAtUtc == c.After.OccurredAtUtc && r.Position < c.After.Position)))
            .OrderByDescending(r => r.Record.OccurredAtUtc)
            .ThenByDescending(r => r.Position)
            .Take(c.Take)
            .Select(r => new AuditRecordRow(r.Record, r.Position));
        return Task.FromResult<IReadOnlyList<AuditRecordRow>>([.. rows]);
    }

    public Task<AuditRecord?> GetByIdAsync(AuditRecordId id, IReadOnlyCollection<AuditCategory> categories, CancellationToken cancellationToken) =>
        Task.FromResult(_rows.Select(r => r.Record).FirstOrDefault(r => r.Id == id && categories.Contains(r.Category)));

    public Task<IReadOnlyList<AuditRecord>> GetEntityHistoryAsync(
        string service, string entityType, string entityId, IReadOnlyCollection<AuditCategory> categories, int take, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<AuditRecord>>(
        [
            .. _rows.Where(r => r.Record.Service == service && r.Record.Entity.Type == entityType && r.Record.Entity.Id == entityId
                    && categories.Contains(r.Record.Category))
                .OrderBy(r => r.Record.OccurredAtUtc).ThenBy(r => r.Position).Take(take).Select(r => r.Record),
        ]);

    public Task<IReadOnlyList<AuditFacetRow>> GetFacetRowsAsync(IReadOnlyCollection<AuditCategory> categories, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<AuditFacetRow>>(
        [
            .. _rows.Select(r => r.Record).Where(r => categories.Contains(r.Category))
                .Select(r => new AuditFacetRow(r.Category, r.Service, r.Entity.Type, r.Action)).Distinct(),
        ]);

    private static bool Contains(string? value, string term) =>
        value is not null && value.Contains(term, StringComparison.OrdinalIgnoreCase);
}

internal sealed class InMemoryUsers : IAuditUserRepository, IAuditUserReadStore
{
    private readonly List<AuditUser> _users = [];

    public IReadOnlyList<AuditUser> All => _users;

    public Task<AuditUser?> GetByIdAsync(AuditUserId id, CancellationToken cancellationToken) =>
        Task.FromResult(_users.FirstOrDefault(u => u.Id == id));

    public Task<IReadOnlyList<AuditUser>> ListByUserNameAsync(string userName, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<AuditUser>>(
            [.. _users.Where(u => string.Equals(u.UserName, userName, StringComparison.OrdinalIgnoreCase))]);

    public void Add(AuditUser user) => _users.Add(user);

    public void Remove(AuditUser user) => _users.Remove(user);

    public Task<IReadOnlyList<AuditUserDto>> SearchAsync(string? search, int limit, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<AuditUserDto>>(
        [
            .. _users.Where(u => search is null
                    || u.UserName.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || u.DisplayName.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || u.Email.Contains(search, StringComparison.OrdinalIgnoreCase))
                .OrderBy(u => u.UserName, StringComparer.Ordinal)
                .Take(limit)
                .Select(u => new AuditUserDto(u.Id.Value, u.UserName, u.DisplayName, u.Email, u.IsActive)),
        ]);
}

using Audit.Application.Features.AuditRecords.Queries;
using Audit.Domain.AuditRecords;
using Audit.Domain.AuditRecords.Enums;
using Audit.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Audit.Infrastructure.Persistence.ReadModels;

/// <summary>Read side of the audit records: no tracking, every query limited to the caller's categories.</summary>
internal sealed class AuditRecordReadStore(AuditDbContext db, IMemoryCache cache) : IAuditRecordReadStore
{
    public static readonly TimeSpan FacetsCacheDuration = TimeSpan.FromMinutes(5);

    public async Task<IReadOnlyList<AuditRecordRow>> SearchAsync(AuditSearchCriteria criteria, CancellationToken cancellationToken)
    {
        var query = Visible(criteria.Categories);

        if (criteria.Service is { } service)
        {
            query = query.Where(r => r.Service == service);
        }

        if (criteria.EntityType is { } entityType)
        {
            query = query.Where(r => r.Entity.Type == entityType);
        }

        if (criteria.EntityId is { } entityId)
        {
            query = query.Where(r => r.Entity.Id == entityId);
        }

        if (criteria.Action is { } action)
        {
            query = query.Where(r => r.Action == action);
        }

        if (criteria.ActorId is { } actorId)
        {
            query = query.Where(r => r.Actor.UserId == actorId);
        }

        if (criteria.CorrelationId is { } correlationId)
        {
            query = query.Where(r => r.CorrelationId == correlationId);
        }

        if (criteria.FromUtc is { } from)
        {
            query = query.Where(r => r.OccurredAtUtc >= from);
        }

        if (criteria.ToUtc is { } to)
        {
            query = query.Where(r => r.OccurredAtUtc <= to);
        }

        if (criteria.Text is { } text)
        {
            var term = text.ToUpperInvariant();
            query = query.Where(r =>
                (r.Entity.Label != null && r.Entity.Label.ToUpper().Contains(term)) ||
                (r.Entity.Id != null && r.Entity.Id.ToUpper().Contains(term)) ||
                (r.Actor.Name != null && r.Actor.Name.ToUpper().Contains(term)));
        }

        if (criteria.After is { } after)
        {
            var time = after.OccurredAtUtc;
            var position = after.Position;
            // The first condition is implied by the second; it is there for Oracle: a plain bound on the time lets the
            // index range scan start at the cursor. Without it the OR is only a filter, and every "load more" walks the
            // index from the newest record down to the cursor (slower the deeper the page; phase D volume check).
            query = query.Where(r => r.OccurredAtUtc <= time
                && (r.OccurredAtUtc < time
                    || (r.OccurredAtUtc == time && EF.Property<long>(r, AuditRecordConfiguration.PositionProperty) < position)));
        }

        var rows = await query
            .OrderByDescending(r => r.OccurredAtUtc)
            .ThenByDescending(r => EF.Property<long>(r, AuditRecordConfiguration.PositionProperty))
            .Take(criteria.Take)
            .Select(r => new { Record = r, Position = EF.Property<long>(r, AuditRecordConfiguration.PositionProperty) })
            .ToListAsync(cancellationToken);

        return [.. rows.Select(r => new AuditRecordRow(r.Record, r.Position))];
    }

    public Task<AuditRecord?> GetByIdAsync(AuditRecordId id, IReadOnlyCollection<AuditCategory> categories, CancellationToken cancellationToken) =>
        Visible(categories).FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

    public async Task<IReadOnlyList<AuditRecord>> GetEntityHistoryAsync(
        string service, string entityType, string entityId, IReadOnlyCollection<AuditCategory> categories, int take, CancellationToken cancellationToken) =>
        await Visible(categories)
            .Where(r => r.Service == service && r.Entity.Type == entityType && r.Entity.Id == entityId)
            .OrderBy(r => r.OccurredAtUtc)
            .ThenBy(r => EF.Property<long>(r, AuditRecordConfiguration.PositionProperty))
            .Take(take)
            .ToListAsync(cancellationToken);

    /// <summary>
    /// The filter values need every distinct (category, service, entity type, action), which is a full scan of the
    /// largest table in the system (about 0.45 s at a million records in the phase D volume check). They change rarely,
    /// so they are kept in memory for <see cref="FacetsCacheDuration"/>: a new service or action shows up in the filter
    /// lists within that time. The records themselves are never cached.
    /// </summary>
    public async Task<IReadOnlyList<AuditFacetRow>> GetFacetRowsAsync(IReadOnlyCollection<AuditCategory> categories, CancellationToken cancellationToken)
    {
        var key = "audit-facets:" + string.Join(',', categories.Order());
        if (cache.TryGetValue(key, out IReadOnlyList<AuditFacetRow>? cached) && cached is not null)
        {
            return cached;
        }

        var rows = await Visible(categories)
            .Select(r => new { r.Category, r.Service, EntityType = r.Entity.Type, r.Action })
            .Distinct()
            .ToListAsync(cancellationToken);
        IReadOnlyList<AuditFacetRow> facets = [.. rows.Select(r => new AuditFacetRow(r.Category, r.Service, r.EntityType, r.Action))];
        cache.Set(key, facets, FacetsCacheDuration);
        return facets;
    }

    private IQueryable<AuditRecord> Visible(IReadOnlyCollection<AuditCategory> categories)
    {
        var allowed = categories.ToList();
        return db.Records.AsNoTracking().Where(r => allowed.Contains(r.Category));
    }
}

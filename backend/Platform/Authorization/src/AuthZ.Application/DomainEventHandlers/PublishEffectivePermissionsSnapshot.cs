using AuthZ.Application.Abstractions;
using AuthZ.Contracts;
using AuthZ.Contracts.Events;
using AuthZ.Domain.Roles;
using AuthZ.Domain.Services;
using BB.Application.Messaging;
using UserAccessAggregate = AuthZ.Domain.UserAccess.UserAccess;

namespace AuthZ.Application.DomainEventHandlers;

/// <summary>
/// Publishes the effective permissions of users whose access changed (role edited, role assigned or removed, user
/// disabled or enabled): recomputes them, gives each user a new snapshot version, and queues an
/// <see cref="EffectivePermissionsSnapshot"/> in the outbox (key = user id, compacted topic). The caller's
/// <c>SaveChanges</c> commits the change and the snapshots together, so services never miss one.
/// </summary>
public sealed class PublishEffectivePermissionsSnapshot(IRoleRepository roles, IOutbox outbox, IClock clock)
{
    /// <param name="pendingRoles">Roles changed or added in this unit of work and not saved yet (they win over the stored ones).</param>
    public async Task ForUsersAsync(
        IReadOnlyCollection<UserAccessAggregate> users, CancellationToken cancellationToken, IReadOnlyCollection<Role>? pendingRoles = null)
    {
        if (users.Count == 0)
        {
            return;
        }

        var pending = pendingRoles ?? [];
        var missing = users.SelectMany(u => u.RoleIds).Distinct().Where(id => pending.All(r => r.Id != id)).ToList();
        var stored = missing.Count == 0 ? [] : await roles.GetByIdsAsync(missing, cancellationToken);
        var known = pending.Concat(stored).ToList();

        var now = clock.UtcNow;
        foreach (var user in users)
        {
            var permissions = EffectivePermissionsCalculator.Calculate(user, known);
            var version = user.RecordEffectivePermissions(permissions);
            outbox.Enqueue(
                Topics.EffectivePermissions,
                user.Id.ToString(),
                new EffectivePermissionsSnapshot(user.Id.Value, permissions, version, now));
        }
    }

    public Task ForUserAsync(UserAccessAggregate user, CancellationToken cancellationToken, IReadOnlyCollection<Role>? pendingRoles = null) =>
        ForUsersAsync([user], cancellationToken, pendingRoles);
}

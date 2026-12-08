using Audit.Domain.AuditUsers;
using Identity.Contracts.IntegrationEvents;

namespace Audit.Application.IntegrationEventHandlers.Identity;

/// <summary>
/// Keeps the user copy in step with the Identity service (<c>identity.users.v1</c>). Does not save: the consumer saves
/// once, with its inbox row.
/// </summary>
public sealed class UserEventsHandler(IAuditUserRepository users)
{
    public async Task HandleAsync(UserRegistered e, CancellationToken cancellationToken) =>
        await UpsertAsync(e.UserId, e.UserName, e.Email, e.DisplayName, e.OccurredAtUtc, cancellationToken);

    public async Task HandleAsync(UserUpdated e, CancellationToken cancellationToken) =>
        await UpsertAsync(e.UserId, e.UserName, e.Email, e.DisplayName, e.OccurredAtUtc, cancellationToken);

    /// <returns>False when the user is unknown here (their registration has not arrived).</returns>
    public Task<bool> HandleAsync(UserDeactivated e, CancellationToken cancellationToken) =>
        SetActiveAsync(e.UserId, false, e.OccurredAtUtc, cancellationToken);

    /// <returns>False when the user is unknown here.</returns>
    public Task<bool> HandleAsync(UserReactivated e, CancellationToken cancellationToken) =>
        SetActiveAsync(e.UserId, true, e.OccurredAtUtc, cancellationToken);

    private async Task UpsertAsync(
        Guid userId, string userName, string email, string displayName, DateTime occurredAtUtc, CancellationToken cancellationToken)
    {
        var id = new AuditUserId(userId);
        var user = await users.GetByIdAsync(id, cancellationToken);
        if (user is null)
        {
            user = AuditUser.Register(id, userName, email, displayName, occurredAtUtc);
            users.Add(user);
        }
        else
        {
            user.UpdateProfile(userName, email, displayName, occurredAtUtc);
        }

        await KeepOneCopyPerUserNameAsync(user, cancellationToken);
    }

    /// <summary>
    /// Identity's user names are unique, so two copies with the same user name mean one of them is stale: a user that
    /// no longer exists in Identity (for example after its database was recreated, the same <c>admin</c> comes back with
    /// a new id). Identity sends no event for such a user, so the copy is dropped here: the copy whose latest event is the
    /// newest keeps the name. Records already stored keep their own copy of the actor's name.
    /// </summary>
    private async Task KeepOneCopyPerUserNameAsync(AuditUser user, CancellationToken cancellationToken)
    {
        var sameName = (await users.ListByUserNameAsync(user.UserName, cancellationToken)).Append(user).DistinctBy(u => u.Id).ToList();
        if (sameName.Count == 1)
        {
            return;
        }

        var newest = sameName.MaxBy(u => u.LastEventAtUtc)!;
        var keep = newest.LastEventAtUtc > user.LastEventAtUtc ? newest : user;
        foreach (var stale in sameName.Where(u => u.Id != keep.Id))
        {
            users.Remove(stale);
        }
    }

    private async Task<bool> SetActiveAsync(Guid userId, bool isActive, DateTime occurredAtUtc, CancellationToken cancellationToken)
    {
        var user = await users.GetByIdAsync(new AuditUserId(userId), cancellationToken);
        if (user is null)
        {
            return false;
        }

        user.SetActive(isActive, occurredAtUtc);
        return true;
    }
}

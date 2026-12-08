using AuthZ.Application.Abstractions;
using AuthZ.Application.DomainEventHandlers;
using AuthZ.Domain.Roles;
using AuthZ.Domain.Services;
using AuthZ.Domain.UserAccess;

namespace AuthZ.Application.Features.UserAccess.Commands.ReconcileSnapshots;

/// <summary>
/// Handles <see cref="ReconcileSnapshotsCommand"/>. A user with no snapshot and no access is fine as is: services treat
/// an unknown user as one without permissions. Returns how many snapshots were published (0 also while the topic is not read yet).
/// </summary>
public sealed class ReconcileSnapshotsCommandHandler(
    IUserAccessRepository users,
    IRoleRepository roles,
    IPublishedSnapshots published,
    PublishEffectivePermissionsSnapshot snapshots,
    IUnitOfWork unitOfWork)
{
    public async Task<int> Handle(ReconcileSnapshotsCommand command, CancellationToken cancellationToken)
    {
        if (!published.IsReady)
        {
            return 0;
        }

        var allRoles = await roles.ListAsync(cancellationToken);
        var outdated = (await users.ListWithAccessAsync(cancellationToken))
            .Where(user =>
            {
                var expected = EffectivePermissionsCalculator.Calculate(user, allRoles);
                var current = published.Get(user.Id.Value);
                return current is null ? expected.Count > 0 || user.PermissionsVersion > 0 : !current.SetEquals(expected);
            })
            .ToList();

        if (outdated.Count == 0)
        {
            return 0;
        }

        await snapshots.ForUsersAsync(outdated, cancellationToken, allRoles);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return outdated.Count;
    }
}

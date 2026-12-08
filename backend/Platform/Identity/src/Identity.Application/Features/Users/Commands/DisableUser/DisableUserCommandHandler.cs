using BB.Application.Messaging;
using BB.Domain;
using Identity.Application.Abstractions;
using Identity.Application.Features.Account;
using Identity.Domain.Users;

namespace Identity.Application.Features.Users.Commands.DisableUser;

/// <summary>
/// Handles <see cref="DisableUserCommand"/>: disables the user (with <c>UserDeactivated</c>, on which Authorization
/// empties their permissions), then revokes their sessions. Disabling a disabled user changes nothing.
/// </summary>
public sealed class DisableUserCommandHandler(IUserRepository users, ISessionStore sessions, IOutbox outbox, IUnitOfWork unitOfWork, IClock clock)
{
    public async Task<Result<UserDto>> Handle(DisableUserCommand command, CancellationToken cancellationToken)
    {
        var id = new UserId(command.Id);
        var user = await users.GetByIdAsync(id, cancellationToken);
        if (user is null)
        {
            return UserErrors.NotFound(id);
        }

        var now = clock.UtcNow;
        if (user.Disable(now))
        {
            outbox.EnqueueDeactivated(user, now);
            outbox.EnqueueSessionRevoked(user.Id, sessionId: null, SecurityReasons.UserDisabled, now);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        // After the commit: the session store saves on its own. Even if this failed, a disabled user cannot refresh.
        await sessions.RevokeAllAsync(user.Id, cancellationToken);
        return user.ToDto(now);
    }
}

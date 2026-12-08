using BB.Application.Messaging;
using BB.Domain;
using Identity.Application.Abstractions;
using Identity.Application.Features.Account;
using Identity.Domain.Users;

namespace Identity.Application.Features.Users.Commands.RevokeUserSessions;

/// <summary>Handles <see cref="RevokeUserSessionsCommand"/>. Returns how many sessions were revoked.</summary>
public sealed class RevokeUserSessionsCommandHandler(IUserRepository users, ISessionStore sessions, IOutbox outbox, IUnitOfWork unitOfWork, IClock clock)
{
    public static Error SessionNotFound(string sessionId) =>
        Error.NotFound("User.Session.NotFound", $"Session '{sessionId}' was not found for this user.");

    public async Task<Result<int>> Handle(RevokeUserSessionsCommand command, CancellationToken cancellationToken)
    {
        var id = new UserId(command.UserId);
        if (await users.GetByIdAsync(id, cancellationToken) is null)
        {
            return UserErrors.NotFound(id);
        }

        int revoked;
        if (command.SessionId is { } sessionId)
        {
            if (!await sessions.RevokeAsync(id, sessionId, cancellationToken))
            {
                return SessionNotFound(sessionId);
            }

            revoked = 1;
        }
        else
        {
            revoked = await sessions.RevokeAllAsync(id, cancellationToken);
        }

        outbox.EnqueueSessionRevoked(id, command.SessionId, SecurityReasons.Administrator, clock.UtcNow);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return revoked;
    }
}

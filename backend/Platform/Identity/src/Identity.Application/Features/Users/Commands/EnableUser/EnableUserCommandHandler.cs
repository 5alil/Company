using BB.Application.Messaging;
using BB.Domain;
using Identity.Application.Abstractions;
using Identity.Domain.Users;

namespace Identity.Application.Features.Users.Commands.EnableUser;

/// <summary>Handles <see cref="EnableUserCommand"/>. Enabling an active user changes nothing.</summary>
public sealed class EnableUserCommandHandler(IUserRepository users, IOutbox outbox, IUnitOfWork unitOfWork, IClock clock)
{
    public async Task<Result<UserDto>> Handle(EnableUserCommand command, CancellationToken cancellationToken)
    {
        var id = new UserId(command.Id);
        var user = await users.GetByIdAsync(id, cancellationToken);
        if (user is null)
        {
            return UserErrors.NotFound(id);
        }

        var now = clock.UtcNow;
        if (user.Enable(now))
        {
            outbox.EnqueueReactivated(user, now);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return user.ToDto(now);
    }
}

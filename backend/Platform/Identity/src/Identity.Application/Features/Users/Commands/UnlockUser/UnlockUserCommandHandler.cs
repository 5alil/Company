using BB.Domain;
using Identity.Application.Abstractions;
using Identity.Domain.Users;

namespace Identity.Application.Features.Users.Commands.UnlockUser;

/// <summary>Handles <see cref="UnlockUserCommand"/>. Unlocking a user who is not locked changes nothing.</summary>
public sealed class UnlockUserCommandHandler(IUserRepository users, IUnitOfWork unitOfWork, IClock clock)
{
    public async Task<Result<UserDto>> Handle(UnlockUserCommand command, CancellationToken cancellationToken)
    {
        var id = new UserId(command.Id);
        var user = await users.GetByIdAsync(id, cancellationToken);
        if (user is null)
        {
            return UserErrors.NotFound(id);
        }

        var now = clock.UtcNow;
        if (user.Unlock(now))
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return user.ToDto(now);
    }
}

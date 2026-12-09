using BB.Application.Messaging;
using BB.Domain;
using Identity.Application.Abstractions;
using Identity.Domain.Users;

namespace Identity.Application.Features.Users.Commands.UpdateUser;

/// <summary>Handles <see cref="UpdateUserCommand"/>. The change and its <c>UserUpdated</c> outbox row are committed together.</summary>
public sealed class UpdateUserCommandHandler(IUserRepository users, IOutbox outbox, IUnitOfWork unitOfWork, IClock clock)
{
    public async Task<Result<UserDto>> Handle(UpdateUserCommand command, CancellationToken cancellationToken)
    {
        var id = new UserId(command.Id);
        var user = await users.GetByIdAsync(id, cancellationToken);
        if (user is null)
        {
            return UserErrors.NotFound(id);
        }

        // Optimistic concurrency (round-2 B-01): a form opened before someone else saved gets 409, not a silent overwrite.
        var current = Concurrency.Check(user, command.Version);
        if (current.IsFailure)
        {
            return Result.Failure<UserDto>([.. current.Errors]);
        }

        var now = clock.UtcNow;
        var updated = user.UpdateProfile(command.Email, command.DisplayName, now);
        if (updated.IsFailure)
        {
            return Result.Failure<UserDto>([.. updated.Errors]);
        }

        if (await users.EmailExistsAsync(user.Email, excludeId: id, cancellationToken))
        {
            return UserErrors.EmailTaken;
        }

        outbox.EnqueueUpdated(user, now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return user.ToDto(now);
    }
}

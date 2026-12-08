using BB.Application.Messaging;
using BB.Domain;
using Identity.Application.Abstractions;
using Identity.Domain.Users;
using Identity.Domain.Users.Policies;

namespace Identity.Application.Features.Users.Commands.CreateUser;

/// <summary>
/// Handles <see cref="CreateUserCommand"/>: validates the profile and the password policy, checks that user name and
/// email are free, saves. The user and its <c>UserRegistered</c> outbox row are committed together.
/// </summary>
public sealed class CreateUserCommandHandler(
    IUserRepository users, IPasswordHasher hasher, PasswordPolicy passwordPolicy, IOutbox outbox, IUnitOfWork unitOfWork, IClock clock)
{
    public const string PasswordField = "InitialPassword";

    public async Task<Result<UserDto>> Handle(CreateUserCommand command, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var policy = passwordPolicy.Validate(command.InitialPassword, PasswordField);

        // Hash only a valid password (hashing is slow on purpose); the profile is validated either way.
        var hash = policy.IsSuccess ? hasher.Hash(command.InitialPassword!) : string.Empty;
        var created = User.CreateLocal(command.UserName, command.Email, command.DisplayName, hash, mustChangePassword: true, now);
        if (created.IsFailure || policy.IsFailure)
        {
            return Result.Failure<UserDto>([.. created.Errors, .. policy.Errors]);
        }

        var user = created.Value;
        var conflicts = new List<Error>();
        if (await users.UserNameExistsAsync(user.UserName, cancellationToken))
        {
            conflicts.Add(UserErrors.UserNameTaken);
        }

        if (await users.EmailExistsAsync(user.Email, excludeId: null, cancellationToken))
        {
            conflicts.Add(UserErrors.EmailTaken);
        }

        if (conflicts.Count > 0)
        {
            return Result.Failure<UserDto>([.. conflicts]);
        }

        users.Add(user);
        outbox.EnqueueRegistered(user, now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return user.ToDto(now);
    }
}

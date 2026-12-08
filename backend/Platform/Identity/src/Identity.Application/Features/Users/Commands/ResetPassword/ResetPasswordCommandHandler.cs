using BB.Application.Messaging;
using BB.Domain;
using Identity.Application.Abstractions;
using Identity.Application.Features.Account;
using Identity.Domain.Users;
using Identity.Domain.Users.Policies;

namespace Identity.Application.Features.Users.Commands.ResetPassword;

/// <summary>
/// Handles <see cref="ResetPasswordCommand"/>: stores the temporary password (must change, lockout cleared), then
/// revokes the user's sessions, so whoever knew the old password is signed out.
/// </summary>
public sealed class ResetPasswordCommandHandler(
    IUserRepository users,
    IPasswordHasher hasher,
    PasswordPolicy passwordPolicy,
    ISessionStore sessions,
    IOutbox outbox,
    IUnitOfWork unitOfWork,
    IClock clock)
{
    public const string PasswordField = "NewPassword";

    public async Task<Result<UserDto>> Handle(ResetPasswordCommand command, CancellationToken cancellationToken)
    {
        var id = new UserId(command.Id);
        var user = await users.GetByIdAsync(id, cancellationToken);
        if (user is null)
        {
            return UserErrors.NotFound(id);
        }

        var policy = passwordPolicy.Validate(command.NewPassword, PasswordField);
        if (policy.IsFailure)
        {
            return Result.Failure<UserDto>([.. policy.Errors]);
        }

        var now = clock.UtcNow;
        var reset = user.ResetPassword(hasher.Hash(command.NewPassword!), now);
        if (reset.IsFailure)
        {
            return Result.Failure<UserDto>([.. reset.Errors]);
        }

        outbox.EnqueuePasswordChanged(user, byAdministrator: true, now);
        outbox.EnqueueSessionRevoked(user.Id, sessionId: null, SecurityReasons.PasswordReset, now);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await sessions.RevokeAllAsync(user.Id, cancellationToken);
        return user.ToDto(now);
    }
}

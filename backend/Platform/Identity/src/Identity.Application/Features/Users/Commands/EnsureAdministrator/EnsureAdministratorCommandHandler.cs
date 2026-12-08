using BB.Domain;
using Identity.Application.Abstractions;
using Identity.Application.Features.Users.Commands.CreateUser;
using Identity.Domain.Users;

namespace Identity.Application.Features.Users.Commands.EnsureAdministrator;

/// <summary>
/// Handles <see cref="EnsureAdministratorCommand"/>. Does nothing once any user exists, so restarting never resets the
/// administrator. Returns the created user, or null when there was nothing to do.
/// </summary>
public sealed class EnsureAdministratorCommandHandler(IUserRepository users, CreateUserCommandHandler createUser)
{
    public async Task<Result<UserDto?>> Handle(EnsureAdministratorCommand command, CancellationToken cancellationToken)
    {
        if (await users.AnyAsync(cancellationToken))
        {
            return Result.Success<UserDto?>(null);
        }

        var created = await createUser.Handle(
            new CreateUserCommand(command.UserName, command.Email, command.DisplayName, command.Password), cancellationToken);
        return created.IsSuccess ? created.Value : Result.Failure<UserDto?>([.. created.Errors]);
    }
}

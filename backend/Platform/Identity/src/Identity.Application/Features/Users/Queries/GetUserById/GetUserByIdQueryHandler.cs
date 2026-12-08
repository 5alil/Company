using BB.Domain;
using Identity.Application.Abstractions;
using Identity.Domain.Users;

namespace Identity.Application.Features.Users.Queries.GetUserById;

/// <summary>Handles <see cref="GetUserByIdQuery"/>. Also used to build token claims from the current profile.</summary>
public sealed class GetUserByIdQueryHandler(IUserReadStore readStore, IClock clock)
{
    public async Task<Result<UserDto>> Handle(GetUserByIdQuery query, CancellationToken cancellationToken)
    {
        var user = await readStore.GetByIdAsync(query.Id, clock.UtcNow, cancellationToken);
        return user is null ? UserErrors.NotFound(new UserId(query.Id)) : user;
    }
}

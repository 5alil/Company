using Identity.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>Loads the whole User aggregate: owned credential and external logins come with it.</summary>
internal sealed class UserRepository(IdentityDbContext db) : IUserRepository
{
    public Task<User?> GetByIdAsync(UserId id, CancellationToken cancellationToken) =>
        db.Users.FirstOrDefaultAsync(u => u.Id == id, cancellationToken);

    public Task<User?> GetByUserNameAsync(string normalizedUserName, CancellationToken cancellationToken) =>
        db.Users.FirstOrDefaultAsync(u => u.UserName == normalizedUserName, cancellationToken);

    public Task<bool> UserNameExistsAsync(string normalizedUserName, CancellationToken cancellationToken) =>
        db.Users.AnyAsync(u => u.UserName == normalizedUserName, cancellationToken);

    public Task<bool> EmailExistsAsync(string normalizedEmail, UserId? excludeId, CancellationToken cancellationToken)
    {
        var query = db.Users.Where(u => u.Email == normalizedEmail);
        if (excludeId is { } excluded)
        {
            query = query.Where(u => u.Id != excluded);
        }

        return query.AnyAsync(cancellationToken);
    }

    public Task<bool> AnyAsync(CancellationToken cancellationToken) => db.Users.AnyAsync(cancellationToken);

    public void Add(User user) => db.Users.Add(user);
}

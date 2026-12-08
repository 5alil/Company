namespace Identity.Domain.Users;

/// <summary>Repository for the Users aggregate (with its credential and external logins).</summary>
public interface IUserRepository
{
    Task<User?> GetByIdAsync(UserId id, CancellationToken cancellationToken);

    /// <summary>Looks up by the normalized (lower-case) user name.</summary>
    Task<User?> GetByUserNameAsync(string normalizedUserName, CancellationToken cancellationToken);

    Task<bool> UserNameExistsAsync(string normalizedUserName, CancellationToken cancellationToken);

    Task<bool> EmailExistsAsync(string normalizedEmail, UserId? excludeId, CancellationToken cancellationToken);

    Task<bool> AnyAsync(CancellationToken cancellationToken);

    void Add(User user);
}

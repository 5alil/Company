namespace Identity.Application.Abstractions;

/// <summary>Result of checking a password against a stored hash.</summary>
public enum PasswordVerification
{
    Failed,
    Success,

    /// <summary>Correct, but the hash uses older parameters: store a new hash of the same password.</summary>
    SuccessRehashNeeded,
}

/// <summary>Slow, salted password hashing. Implemented in Infrastructure.</summary>
public interface IPasswordHasher
{
    string Hash(string password);

    /// <summary>
    /// Checks <paramref name="password"/> against <paramref name="passwordHash"/>. With a null hash (unknown user) it still
    /// does the same work against a dummy hash and returns <see cref="PasswordVerification.Failed"/>, so response time does
    /// not reveal whether a user name exists.
    /// </summary>
    PasswordVerification Verify(string? passwordHash, string password);
}

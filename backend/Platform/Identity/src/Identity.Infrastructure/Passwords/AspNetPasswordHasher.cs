using Identity.Application.Abstractions;
using Microsoft.AspNetCore.Identity;

namespace Identity.Infrastructure.Passwords;

/// <summary>
/// <see cref="IPasswordHasher"/> on ASP.NET Core Identity's hasher (PBKDF2 with HMAC-SHA512, random salt, many
/// iterations; the format carries its parameters, so they can be raised later and old hashes upgraded at sign-in).
/// </summary>
internal sealed class AspNetPasswordHasher : Application.Abstractions.IPasswordHasher
{
    // The ASP.NET Core hasher takes a user object but does not use it.
    private static readonly object NoUser = new();
    private static readonly PasswordHasher<object> Inner = new();
    private static readonly Lazy<string> DummyHash = new(() => Inner.HashPassword(NoUser, Guid.NewGuid().ToString("N")));

    public string Hash(string password) => Inner.HashPassword(NoUser, password);

    public PasswordVerification Verify(string? passwordHash, string password)
    {
        if (passwordHash is null)
        {
            Inner.VerifyHashedPassword(NoUser, DummyHash.Value, password);
            return PasswordVerification.Failed;
        }

        return Inner.VerifyHashedPassword(NoUser, passwordHash, password) switch
        {
            PasswordVerificationResult.Success => PasswordVerification.Success,
            PasswordVerificationResult.SuccessRehashNeeded => PasswordVerification.SuccessRehashNeeded,
            _ => PasswordVerification.Failed,
        };
    }
}

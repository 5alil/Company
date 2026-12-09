using System.Security.Claims;
using System.Text;
using BB.Security;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Notification.IntegrationTests.Support;

/// <summary>
/// Access tokens shaped like Identity's (issuer, audience <c>company-api</c>, type <c>at+jwt</c>, <c>sub</c> = user id),
/// signed with a test key that the test hosts trust instead of Identity's JWKS.
/// </summary>
internal static class TestTokens
{
    public const string Issuer = "http://test-issuer/";
    public const string Audience = "company-api";

    public static readonly SymmetricSecurityKey Key = new(Encoding.UTF8.GetBytes("notification-tests-signing-key-0123456789abcdef"));

    public static string For(Guid userId, TimeSpan? lifetime = null)
    {
        var now = DateTime.UtcNow;
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = Audience,
            TokenType = "at+jwt",
            Subject = new ClaimsIdentity([new Claim(TokenClaimTypes.Subject, userId.ToString())]),
            NotBefore = now.AddSeconds(-5),
            IssuedAt = now.AddSeconds(-5),
            Expires = now + (lifetime ?? TimeSpan.FromMinutes(15)),
            SigningCredentials = new SigningCredentials(Key, SecurityAlgorithms.HmacSha256),
        });
    }
}

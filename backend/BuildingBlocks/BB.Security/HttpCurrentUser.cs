using System.Security.Claims;
using BB.Application.Security;
using Microsoft.AspNetCore.Http;

namespace BB.Security;

/// <summary><see cref="ICurrentUser"/> from the validated access token of the current HTTP request.</summary>
internal sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => accessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;

    public Guid? UserId => IsAuthenticated && Guid.TryParse(Claim(TokenClaimTypes.Subject), out var id) ? id : null;

    public string? Name => Claim(TokenClaimTypes.Name);

    public string? Email => Claim(TokenClaimTypes.Email);

    public string? UserName => Claim(TokenClaimTypes.PreferredUserName);

    public string? SessionId => Claim(TokenClaimTypes.SessionId);

    private string? Claim(string type) => IsAuthenticated ? Principal!.FindFirst(type)?.Value : null;
}

namespace Web.Bff.Auth;

/// <summary>Body of <c>POST /bff/auth/token</c>: what the SPA's <c>/auth/callback</c> page received.</summary>
/// <param name="Code">The authorization code.</param>
/// <param name="State">The <c>state</c> parameter; must be the one this browser's sign-in started with.</param>
/// <param name="Iss">The <c>iss</c> parameter (RFC 9207); must be our Identity issuer.</param>
public sealed record TokenRequest(string? Code, string? State, string? Iss);

/// <summary>Answer of <c>/bff/auth/token</c> and <c>/bff/auth/refresh</c>. The refresh token stays in its cookie.</summary>
/// <param name="ExpiresIn">Seconds until the access token expires.</param>
public sealed record AccessTokenResponse(string AccessToken, int ExpiresIn);

/// <summary>Answer of <c>/bff/auth/me</c>.</summary>
public sealed record CurrentUserResponse(string Id, string Name, string Email, IReadOnlyList<string> Permissions);

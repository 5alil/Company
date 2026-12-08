using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace Web.Bff.Auth;

/// <summary>Outcome of a call to Identity's token endpoint.</summary>
/// <param name="Error">OAuth error code (<c>invalid_grant</c>, ...); <see cref="IdentityTokenClient.Unavailable"/> when
/// Identity could not be reached. Null on success.</param>
public sealed record TokenResult(string? AccessToken, int ExpiresIn, string? RefreshToken, string? Error)
{
    public bool Succeeded => Error is null && !string.IsNullOrEmpty(AccessToken);

    public static TokenResult Failed(string error) => new(null, 0, null, error);
}

/// <summary>
/// Back channel from Web.Bff to Identity as the confidential client <c>web-bff</c> (client secret in the form body):
/// code exchange with the PKCE verifier, refresh, revocation. Never called by the browser.
/// </summary>
public sealed class IdentityTokenClient(HttpClient http, IOptions<BffAuthOptions> options, ILogger<IdentityTokenClient> logger)
{
    public const string Unavailable = "temporarily_unavailable";

    public Task<TokenResult> ExchangeCodeAsync(string code, string codeVerifier, string redirectUri, CancellationToken cancellationToken) =>
        RequestTokenAsync(
            new()
            {
                ["grant_type"] = "authorization_code",
                ["code"] = code,
                ["code_verifier"] = codeVerifier,
                ["redirect_uri"] = redirectUri,
            },
            cancellationToken);

    public Task<TokenResult> RefreshAsync(string refreshToken, CancellationToken cancellationToken) =>
        RequestTokenAsync(new() { ["grant_type"] = "refresh_token", ["refresh_token"] = refreshToken }, cancellationToken);

    /// <summary>Revokes a refresh token; Identity then ends its whole session. Best effort: failures are logged.</summary>
    public async Task RevokeAsync(string refreshToken, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await http.PostAsync(
                options.Value.RevocationEndpoint,
                ClientForm(new() { ["token"] = refreshToken, ["token_type_hint"] = "refresh_token" }),
                cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Identity refused the refresh token revocation: {Status}", (int)response.StatusCode);
            }
        }
        catch (HttpRequestException ex)
        {
            logger.LogWarning(ex, "Identity could not be reached to revoke a refresh token");
        }
    }

    private async Task<TokenResult> RequestTokenAsync(Dictionary<string, string> parameters, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await http.PostAsync(options.Value.TokenEndpoint, ClientForm(parameters), cancellationToken);
            var body = await response.Content.ReadFromJsonAsync<TokenEndpointResponse>(cancellationToken);
            if (response.IsSuccessStatusCode && !string.IsNullOrEmpty(body?.AccessToken))
            {
                return new TokenResult(body.AccessToken, body.ExpiresIn ?? 0, body.RefreshToken, null);
            }

            var error = body?.Error ?? (response.IsSuccessStatusCode ? "invalid_response" : $"http_{(int)response.StatusCode}");
            logger.LogInformation("Identity token request ({GrantType}) failed: {Error} {Description}",
                parameters["grant_type"], error, body?.ErrorDescription);
            return TokenResult.Failed(error);
        }
        catch (Exception ex) when ((ex is HttpRequestException or JsonException or NotSupportedException or TaskCanceledException)
            && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Identity token endpoint could not be reached");
            return TokenResult.Failed(Unavailable);
        }
    }

    private FormUrlEncodedContent ClientForm(Dictionary<string, string> parameters)
    {
        parameters["client_id"] = options.Value.ClientId;
        parameters["client_secret"] = options.Value.ClientSecret;
        return new FormUrlEncodedContent(parameters);
    }

    private sealed record TokenEndpointResponse(
        [property: JsonPropertyName("access_token")] string? AccessToken,
        [property: JsonPropertyName("expires_in")] int? ExpiresIn,
        [property: JsonPropertyName("refresh_token")] string? RefreshToken,
        [property: JsonPropertyName("error")] string? Error,
        [property: JsonPropertyName("error_description")] string? ErrorDescription);
}

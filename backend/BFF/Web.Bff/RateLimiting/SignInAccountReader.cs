using System.Text.Json;

namespace Web.Bff.RateLimiting;

/// <summary>
/// Round-2 A-07: reads the <c>userName</c> of a password post (<c>POST /identity/account/*</c>, JSON) before the rate
/// limiter runs, so the sign-in limit counts per account instead of per IP address. Behind a NAT or a corporate proxy
/// every user has the same address; one shared bucket of 10 a minute would lock a whole office out. The body is buffered
/// and rewound, so the gateway still forwards it unchanged. Anything unusual (no JSON, too big, no user name) leaves the
/// request to the per-IP bucket.
/// </summary>
public sealed class SignInAccountReader(RequestDelegate next)
{
    public const string ItemKey = "rate-limit:sign-in-account";
    private const int MaxBodyBytes = 16 * 1024;

    public async Task InvokeAsync(HttpContext http)
    {
        if (AuthRateLimiting.IsPasswordPost(http.Request)
            && http.Request.ContentLength is > 0 and <= MaxBodyBytes
            && http.Request.ContentType?.StartsWith("application/json", StringComparison.OrdinalIgnoreCase) == true)
        {
            http.Request.EnableBuffering(MaxBodyBytes);
            try
            {
                using var document = await JsonDocument.ParseAsync(http.Request.Body, cancellationToken: http.RequestAborted);
                if (document.RootElement.ValueKind == JsonValueKind.Object
                    && TryGetUserName(document.RootElement, out var userName))
                {
                    http.Items[ItemKey] = userName.Trim().ToUpperInvariant();
                }
            }
            catch (JsonException)
            {
                // Not ours to judge: Identity answers 400, the per-IP bucket counts it.
            }
            finally
            {
                http.Request.Body.Position = 0;
            }
        }

        await next(http);
    }

    private static bool TryGetUserName(JsonElement body, out string userName)
    {
        foreach (var property in body.EnumerateObject())
        {
            if (property.NameEquals("userName") || property.Name.Equals("userName", StringComparison.OrdinalIgnoreCase))
            {
                if (property.Value.ValueKind == JsonValueKind.String && property.Value.GetString() is { Length: > 0 and <= 256 } value
                    && !string.IsNullOrWhiteSpace(value))
                {
                    userName = value;
                    return true;
                }
            }
        }

        userName = string.Empty;
        return false;
    }
}

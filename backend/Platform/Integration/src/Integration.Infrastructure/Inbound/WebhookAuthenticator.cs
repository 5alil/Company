using System.Net;
using Integration.Application.Abstractions;
using Integration.Domain.Partners;
using Microsoft.Extensions.Options;

namespace Integration.Infrastructure.Inbound;

/// <summary>Why a webhook was refused. Only <see cref="RateLimited"/> is told to the partner (429); the rest is a bare 401.</summary>
public enum WebhookRefusal
{
    None = 0,
    MissingHeaders,
    UnknownKey,
    UnknownPartner,
    RateLimited,
    AddressNotAllowed,
    PartnerDisabled,
    EventNotAllowed,
    KeyInactive,
    TimestampOutsideWindow,
    BadSignature,
}

/// <summary>The headers and body of one webhook as received.</summary>
internal sealed record WebhookRequest(string? KeyId, string? Timestamp, string? Signature, string EventType, ReadOnlyMemory<byte> Body, IPAddress? RemoteAddress);

internal sealed record WebhookCheck(WebhookRefusal Refusal, string? PartnerId, string? ConnectorId, string? KeyId, TimeSpan? RetryAfter)
{
    public bool IsAccepted => Refusal == WebhookRefusal.None;
}

/// <summary>
/// The Gateway's checks of a partner webhook (docs/INTEGRATION-PLAN.md D13, §9 steps 1-2), cheap ones first: the key
/// (cached), the partner's rate limit and IP allow-list, partner enabled, event allowed (by the partner and declared by
/// its connector), key active, timestamp within ±5 minutes, then the HMAC-SHA256 signature compared in constant time.
/// </summary>
internal sealed class WebhookAuthenticator(
    IPartnerDirectory directory, PartnerRateLimiter limiter, IConnectorCatalog catalog, IOptions<GatewayOptions> options, TimeProvider time)
{
    public async Task<WebhookCheck> CheckAsync(WebhookRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(request.KeyId) || string.IsNullOrEmpty(request.Timestamp) || string.IsNullOrEmpty(request.Signature))
        {
            return Refuse(WebhookRefusal.MissingHeaders, null, null, request.KeyId);
        }

        var key = await directory.GetKeyAsync(request.KeyId, cancellationToken);
        if (key is null)
        {
            return Refuse(WebhookRefusal.UnknownKey, null, null, request.KeyId);
        }

        var partner = await directory.GetPartnerAsync(key.PartnerId, cancellationToken);
        if (partner is null)
        {
            return Refuse(WebhookRefusal.UnknownPartner, key.PartnerId, null, key.KeyId);
        }

        if (limiter.TryAcquire(partner.Id, partner.RateLimitPerMinute) is { } retryAfter)
        {
            return new WebhookCheck(WebhookRefusal.RateLimited, partner.Id, partner.ConnectorId, key.KeyId, retryAfter);
        }

        if (!Partner.IsAddressAllowed(partner.IpAllowList, request.RemoteAddress))
        {
            return Refuse(WebhookRefusal.AddressNotAllowed, partner.Id, partner.ConnectorId, key.KeyId);
        }

        if (!partner.Enabled)
        {
            return Refuse(WebhookRefusal.PartnerDisabled, partner.Id, partner.ConnectorId, key.KeyId);
        }

        var connector = catalog.Find(partner.ConnectorId);
        if (!partner.AllowedEvents.Contains(request.EventType, StringComparer.Ordinal)
            || connector is null
            || !connector.InboundEvents.Contains(request.EventType, StringComparer.Ordinal))
        {
            return Refuse(WebhookRefusal.EventNotAllowed, partner.Id, partner.ConnectorId, key.KeyId);
        }

        var now = time.GetUtcNow();
        if (!key.IsActive(now.UtcDateTime))
        {
            return Refuse(WebhookRefusal.KeyInactive, partner.Id, partner.ConnectorId, key.KeyId);
        }

        if (WebhookSignature.ParseTimestamp(request.Timestamp) is not { } seconds
            || Math.Abs(now.ToUnixTimeSeconds() - seconds) > options.Value.TimestampTolerance.TotalSeconds)
        {
            return Refuse(WebhookRefusal.TimestampOutsideWindow, partner.Id, partner.ConnectorId, key.KeyId);
        }

        if (!WebhookSignature.Verify(key.Secret, request.Timestamp, request.Body.Span, request.Signature))
        {
            return Refuse(WebhookRefusal.BadSignature, partner.Id, partner.ConnectorId, key.KeyId);
        }

        return new WebhookCheck(WebhookRefusal.None, partner.Id, partner.ConnectorId, key.KeyId, null);
    }

    private static WebhookCheck Refuse(WebhookRefusal refusal, string? partnerId, string? connectorId, string? keyId) =>
        new(refusal, partnerId, connectorId, keyId, null);
}

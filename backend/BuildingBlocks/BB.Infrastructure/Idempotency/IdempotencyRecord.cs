namespace BB.Infrastructure.Idempotency;

/// <summary>One <c>Idempotency-Key</c> (hashed with its user and path), its request fingerprint and, once done, its response.</summary>
public sealed class IdempotencyRecord
{
    public required string KeyHash { get; init; }

    public required string Fingerprint { get; init; }

    public DateTime CreatedAtUtc { get; init; }

    public DateTime ExpiresAtUtc { get; init; }

    /// <summary>Null while the request runs.</summary>
    public int? ResponseStatus { get; set; }

    public string? ContentType { get; set; }

    public string? Location { get; set; }

    public byte[]? Body { get; set; }
}

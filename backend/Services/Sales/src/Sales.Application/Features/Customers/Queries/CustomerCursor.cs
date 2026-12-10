using System.Buffers.Text;
using System.Text.Json;

namespace Sales.Application.Features.Customers.Queries;

/// <summary>
/// Position in the customer list: the last row's upper-case name, as the database computed it (the list is ordered
/// by UPPER(NAME)), and its email (unique, so the pair orders every row). Sent to clients as an opaque base64url string.
/// </summary>
public sealed record CustomerCursor(string NameKey, string Email)
{
    public string Encode() => Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(new Wire(NameKey, Email)));

    /// <returns>Null when <paramref name="value"/> is not a cursor this service issued.</returns>
    public static CustomerCursor? TryDecode(string value)
    {
        try
        {
            var wire = JsonSerializer.Deserialize<Wire>(Base64Url.DecodeFromChars(value));
            return wire is { N: { } name, E: { } email } ? new CustomerCursor(name, email) : null;
        }
        catch (Exception ex) when (ex is FormatException or JsonException)
        {
            return null;
        }
    }

    private sealed record Wire(string? N, string? E);
}

using System.Buffers.Text;
using System.Globalization;
using System.Text;

namespace Audit.Application.Features.AuditRecords.Queries;

/// <summary>
/// Keyset paging position: the last record of a page (time, then storage position). The next page starts strictly after it, so a page
/// costs the same however deep it is, and records added meanwhile do not shift the pages. Sent to clients as an opaque
/// URL-safe string.
/// </summary>
public sealed record AuditCursor(DateTime OccurredAtUtc, long Position)
{
    public string Encode() =>
        Base64Url.EncodeToString(Encoding.UTF8.GetBytes(
            OccurredAtUtc.Ticks.ToString(CultureInfo.InvariantCulture) + "_" + Position.ToString(CultureInfo.InvariantCulture)));

    public static bool TryDecode(string value, out AuditCursor? cursor)
    {
        cursor = null;
        try
        {
            var parts = Encoding.UTF8.GetString(Base64Url.DecodeFromChars(value)).Split('_');
            if (parts.Length == 2
                && long.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var ticks)
                && ticks >= DateTime.MinValue.Ticks && ticks <= DateTime.MaxValue.Ticks
                && long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var position))
            {
                cursor = new AuditCursor(new DateTime(ticks, DateTimeKind.Utc), position);
                return true;
            }
        }
        catch (FormatException)
        {
        }

        return false;
    }
}

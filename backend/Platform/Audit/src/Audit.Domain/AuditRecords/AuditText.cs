namespace Audit.Domain.AuditRecords;

/// <summary>
/// Text limits of audit records. An audit record is never refused because a value is too long: the value is cut and
/// marked with "…", so the record still says who did what and when.
/// </summary>
public static class AuditText
{
    public const char Ellipsis = '…';

    public static string? Cut(string? value, int maxLength)
    {
        if (value is null || value.Length <= maxLength)
        {
            return value;
        }

        return string.Concat(value.AsSpan(0, maxLength - 1), Ellipsis.ToString());
    }
}

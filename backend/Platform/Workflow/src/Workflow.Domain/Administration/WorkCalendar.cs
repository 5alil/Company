namespace Workflow.Domain.Administration;

/// <summary>One working interval of a day, as times since midnight on the calendar's own clock.</summary>
public readonly record struct WorkInterval(TimeSpan From, TimeSpan To);

/// <summary>
/// Working hours: a week of intervals in one time zone, and the days that differ from the week (a holiday has no
/// interval, a working day off the week has its own). Deadlines "in business time" are counted on it. Pure: the
/// arithmetic is done on the calendar's wall clock, so a day keeps its written hours when the clocks change.
/// </summary>
public sealed class WorkCalendar
{
    /// <summary>How far the arithmetic looks for working time before it gives up: ten years.</summary>
    private const int MaxDays = 3660;

    private static readonly WorkInterval[] WholeDay = [new(TimeSpan.Zero, TimeSpan.FromHours(24))];

    private readonly IReadOnlyDictionary<DayOfWeek, IReadOnlyList<WorkInterval>> _week;
    private readonly IReadOnlyDictionary<DateOnly, IReadOnlyList<WorkInterval>> _days;

    public WorkCalendar(
        TimeZoneInfo zone,
        IReadOnlyDictionary<DayOfWeek, IReadOnlyList<WorkInterval>> week,
        IReadOnlyDictionary<DateOnly, IReadOnlyList<WorkInterval>>? days = null)
    {
        ArgumentNullException.ThrowIfNull(zone);
        ArgumentNullException.ThrowIfNull(week);
        Zone = zone;
        _week = week;
        _days = days ?? new Dictionary<DateOnly, IReadOnlyList<WorkInterval>>();
    }

    /// <summary>Every day, all day, UTC: business time is calendar time.</summary>
    public static WorkCalendar Always { get; } = new(
        TimeZoneInfo.Utc,
        Enum.GetValues<DayOfWeek>().ToDictionary(day => day, IReadOnlyList<WorkInterval> (_) => WholeDay));

    public TimeZoneInfo Zone { get; }

    /// <summary>The working intervals of a date, the earliest first; none on a day off.</summary>
    public IReadOnlyList<WorkInterval> IntervalsOf(DateOnly date) =>
        _days.TryGetValue(date, out var special) ? special : _week.TryGetValue(date.DayOfWeek, out var usual) ? usual : [];

    /// <summary>
    /// The moment that lies this much working time after <paramref name="fromUtc"/>; before it when the time is
    /// negative. No time at all gives the next working moment, which is <paramref name="fromUtc"/> itself inside
    /// working hours. Null when the calendar has no working time left to count on.
    /// </summary>
    public DateTime? Add(DateTime fromUtc, TimeSpan working)
    {
        var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(fromUtc, DateTimeKind.Utc), Zone);
        return working < TimeSpan.Zero ? Back(local, working.Negate()) : Forward(local, working);
    }

    /// <summary>The working time between two moments; none when the second is not after the first.</summary>
    public TimeSpan Between(DateTime fromUtc, DateTime toUtc)
    {
        if (toUtc <= fromUtc)
        {
            return TimeSpan.Zero;
        }

        var from = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(fromUtc, DateTimeKind.Utc), Zone);
        var to = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(toUtc, DateTimeKind.Utc), Zone);
        var total = TimeSpan.Zero;
        for (var date = DateOnly.FromDateTime(from); date <= DateOnly.FromDateTime(to); date = date.AddDays(1))
        {
            var midnight = date.ToDateTime(TimeOnly.MinValue);
            foreach (var interval in IntervalsOf(date))
            {
                var start = Later(midnight + interval.From, from);
                var end = Earlier(midnight + interval.To, to);
                if (end > start)
                {
                    total += end - start;
                }
            }
        }

        return total;
    }

    private DateTime? Forward(DateTime local, TimeSpan remaining)
    {
        var date = DateOnly.FromDateTime(local);
        for (var day = 0; day < MaxDays; day++, date = date.AddDays(1))
        {
            var midnight = date.ToDateTime(TimeOnly.MinValue);
            foreach (var interval in IntervalsOf(date))
            {
                var start = Later(midnight + interval.From, local);
                var end = midnight + interval.To;
                if (start >= end)
                {
                    continue;
                }

                if (remaining <= end - start)
                {
                    return ToUtc(start + remaining);
                }

                remaining -= end - start;
            }
        }

        return null;
    }

    private DateTime? Back(DateTime local, TimeSpan remaining)
    {
        var date = DateOnly.FromDateTime(local);
        for (var day = 0; day < MaxDays; day++, date = date.AddDays(-1))
        {
            var midnight = date.ToDateTime(TimeOnly.MinValue);
            foreach (var interval in IntervalsOf(date).Reverse())
            {
                var start = midnight + interval.From;
                var end = Earlier(midnight + interval.To, local);
                if (start >= end)
                {
                    continue;
                }

                if (remaining <= end - start)
                {
                    return ToUtc(end - remaining);
                }

                remaining -= end - start;
            }
        }

        return null;
    }

    /// <summary>A wall-clock time the clocks skip (the hour lost in spring) is read as the first time after it.</summary>
    private DateTime ToUtc(DateTime local)
    {
        var wall = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        while (Zone.IsInvalidTime(wall))
        {
            wall = wall.AddMinutes(15);
        }

        return TimeZoneInfo.ConvertTimeToUtc(wall, Zone);
    }

    private static DateTime Later(DateTime a, DateTime b) => a > b ? a : b;

    private static DateTime Earlier(DateTime a, DateTime b) => a < b ? a : b;
}

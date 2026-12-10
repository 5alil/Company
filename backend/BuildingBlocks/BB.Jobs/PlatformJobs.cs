using BB.Jobs.Definitions;
using BB.Jobs.Hosting;

namespace BB.Jobs;

/// <summary>Names and definitions every worker shares.</summary>
public static class PlatformJobs
{
    /// <summary><c>&lt;service&gt;.jobs.history-purge</c>: the run-history purge that every worker runs.</summary>
    public static string HistoryPurgeId(string serviceName) => $"{serviceName}.jobs.history-purge";

    /// <summary>
    /// The JOB_LOCK rows a worker needs (<c>new JobLockConfiguration(PlatformJobs.LockNames("sales", SalesJobs.All))</c>
    /// in the service's DbContext): every definition that does not allow concurrent runs, and the history purge.
    /// </summary>
    public static string[] LockNames(string serviceName, IEnumerable<JobDefinition> definitions) =>
        [.. definitions.Where(d => !d.AllowConcurrent).Select(d => d.Id).Append(HistoryPurgeId(serviceName)).Distinct(StringComparer.Ordinal)];

    /// <summary>The connection string a worker uses unless <c>Jobs:Storage:ConnectionStringName</c> names one: <c>SalesDb</c> for <c>sales</c>.</summary>
    public static string DefaultConnectionStringName(string serviceName) =>
        string.Concat(serviceName.Split('-').Select(part => part.Length == 0 ? part : char.ToUpperInvariant(part[0]) + part[1..])) + "Db";

    internal static JobDefinition HistoryPurge(string serviceName, JobHistorySettings settings) => new()
    {
        Id = HistoryPurgeId(serviceName),
        Name = "Purge job history",
        NameAr = "حذف سجل المهام القديم",
        Description = $"Deletes job runs and their events older than the retention ({settings.Days} days by default).",
        DescriptionAr = $"يحذف تشغيلات المهام وأحداثها الأقدم من مدة الاحتفاظ ({settings.Days} يومًا افتراضيًا).",
        Kind = JobKind.Recurring,
        Cron = settings.PurgeCron,
        Retries = 2,
        Timeout = TimeSpan.FromHours(1),
    };
}

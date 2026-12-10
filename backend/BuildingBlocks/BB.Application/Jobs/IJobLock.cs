namespace BB.Application.Jobs;

/// <summary>
/// Round-3 A-02: runs a background job on one pod at a time. Every pod of a service runs the same hosted services, so a
/// job that must not run twice (a retention sweep, a reconciler) asks this lock first.
/// </summary>
public interface IJobLock
{
    /// <summary>
    /// Runs <paramref name="work"/> when no other pod holds <paramref name="jobName"/> and the job's last successful run
    /// started at least <paramref name="minimumGap"/> ago. The lock is held for the length of the run and ends with it,
    /// or with the pod's database session, so a pod that dies never keeps it.
    /// </summary>
    Task<JobLockOutcome> RunAsync(string jobName, TimeSpan minimumGap, Func<CancellationToken, Task> work, CancellationToken cancellationToken);
}

public enum JobLockOutcome
{
    /// <summary>This pod ran the job.</summary>
    Ran,

    /// <summary>Another pod is running it now.</summary>
    HeldElsewhere,

    /// <summary>Another pod ran it less than the minimum gap ago.</summary>
    RanRecently,
}

namespace BB.Infrastructure.Jobs;

/// <summary>
/// One row of JOB_LOCK per single-holder job (round-3 A-02). <see cref="EfJobLock{TDbContext}"/> locks the row with
/// <c>SELECT … FOR UPDATE NOWAIT</c> for the length of a run. <see cref="LastRunUtc"/> is when the last successful run
/// started, so pods whose timers tick a little apart do not repeat a run another pod has just finished.
/// </summary>
public sealed class JobLock
{
    public JobLock(string name) => Name = name;

    public string Name { get; private set; }

    /// <summary>Host name of the pod that ran the job last.</summary>
    public string? LockedBy { get; private set; }

    /// <summary>When the last successful run started.</summary>
    public DateTime? LastRunUtc { get; private set; }
}

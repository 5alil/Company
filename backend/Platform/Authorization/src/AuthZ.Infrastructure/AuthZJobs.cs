namespace AuthZ.Infrastructure;

/// <summary>
/// Names of the Authorization jobs that run on one pod at a time (round-3 A-02). Each has a JOB_LOCK row, seeded by
/// the migration that adds it, and runs through <see cref="BB.Application.Jobs.IJobLock"/>.
/// </summary>
public static class AuthZJobs
{
    /// <summary>Republishes missing or stale permission snapshots after a start (AuthZ.Api's SnapshotReconciler).</summary>
    public const string SnapshotReconciler = "snapshot-reconciler";
}

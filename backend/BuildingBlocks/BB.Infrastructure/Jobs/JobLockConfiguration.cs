using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BB.Infrastructure.Jobs;

/// <summary>
/// Maps <see cref="JobLock"/> to JOB_LOCK in the DbContext's default schema and seeds one row per job name, so the
/// migration that adds a job also adds its row.
/// </summary>
public sealed class JobLockConfiguration(params string[] jobNames) : IEntityTypeConfiguration<JobLock>
{
    public const string TableName = "JOB_LOCK";

    public void Configure(EntityTypeBuilder<JobLock> builder)
    {
        builder.ToTable(TableName);
        builder.HasKey(l => l.Name).HasName("PK_JOB_LOCK");
        builder.Property(l => l.Name).HasColumnName("NAME").HasMaxLength(100).ValueGeneratedNever();
        builder.Property(l => l.LockedBy).HasColumnName("LOCKED_BY").HasMaxLength(200);
        builder.Property(l => l.LastRunUtc).HasColumnName("LAST_RUN_UTC")
            .HasConversion(v => v, v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);
        builder.HasData(jobNames.Select(name => new JobLock(name)));
    }
}

using BB.Application.Jobs;
using BB.Infrastructure.Jobs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace BB.Messaging.Tests;

/// <summary>JOB_LOCK under a test-only name, in the connection user's schema, created and dropped by the test.</summary>
public sealed class OracleJobLockDbContext(DbContextOptions<OracleJobLockDbContext> options) : DbContext(options)
{
    public const string LockTable = "TEST_JOB_LOCK";
    public const string Job = "test-job";

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfiguration(new JobLockConfiguration(Job));
        modelBuilder.Entity<JobLock>(b =>
        {
            b.ToTable(LockTable);
            b.HasKey(l => l.Name).HasName("PK_" + LockTable);
        });
    }
}

/// <summary>Round-3 A-02: a single-holder job on Oracle (the real <c>FOR UPDATE NOWAIT</c>), as two pods would run it.</summary>
public sealed class JobLockOracleTests : IAsyncLifetime
{
    private ServiceProvider? _provider;

    private ServiceProvider Provider => _provider!;

    public async Task InitializeAsync()
    {
        var connectionString = Environment.GetEnvironmentVariable(OracleFactAttribute.Variable);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return;
        }

        var services = new ServiceCollection();
        services.AddDbContext<OracleJobLockDbContext>(o => o.UseOracle(connectionString));
        _provider = services.BuildServiceProvider();

        await DropTableAsync();
        await using var scope = Provider.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<OracleJobLockDbContext>().GetService<IRelationalDatabaseCreator>().CreateTablesAsync();
    }

    public async Task DisposeAsync()
    {
        if (_provider is null)
        {
            return;
        }

        await DropTableAsync();
        await _provider.DisposeAsync();
    }

    [OracleFact]
    public async Task While_one_pod_runs_the_job_the_other_is_refused_and_afterwards_skips_the_cycle()
    {
        var podA = Lock();
        var podB = Lock();
        var started = new TaskCompletionSource();
        var release = new TaskCompletionSource();

        var runA = podA.RunAsync(OracleJobLockDbContext.Job, TimeSpan.FromMinutes(30), async _ =>
        {
            started.SetResult();
            await release.Task;
        }, default);
        await started.Task;

        var ranB = false;
        Assert.Equal(JobLockOutcome.HeldElsewhere, await podB.RunAsync(OracleJobLockDbContext.Job, TimeSpan.FromMinutes(30), _ =>
        {
            ranB = true;
            return Task.CompletedTask;
        }, default));

        release.SetResult();
        Assert.Equal(JobLockOutcome.Ran, await runA);
        Assert.Equal(JobLockOutcome.RanRecently, await podB.RunAsync(OracleJobLockDbContext.Job, TimeSpan.FromMinutes(30), _ =>
        {
            ranB = true;
            return Task.CompletedTask;
        }, default));
        Assert.False(ranB);
    }

    [OracleFact]
    public async Task A_failed_run_is_not_recorded_so_the_next_tick_retries()
    {
        var pod = Lock();

        await Assert.ThrowsAsync<InvalidOperationException>(() => pod.RunAsync(
            OracleJobLockDbContext.Job, TimeSpan.FromMinutes(30), _ => throw new InvalidOperationException("boom"), default));

        var ran = false;
        Assert.Equal(JobLockOutcome.Ran, await pod.RunAsync(OracleJobLockDbContext.Job, TimeSpan.FromMinutes(30), _ =>
        {
            ran = true;
            return Task.CompletedTask;
        }, default));
        Assert.True(ran);
    }

    private EfJobLock<OracleJobLockDbContext> Lock() => new(Provider.GetRequiredService<IServiceScopeFactory>(), TimeProvider.System);

    private async Task DropTableAsync()
    {
        await using var scope = Provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OracleJobLockDbContext>();
        // Constant test table name, not input.
        var drop = $"BEGIN EXECUTE IMMEDIATE 'DROP TABLE {OracleJobLockDbContext.LockTable} PURGE'; EXCEPTION WHEN OTHERS THEN IF SQLCODE != -942 THEN RAISE; END IF; END;";
        await db.Database.ExecuteSqlRawAsync(drop);
    }
}

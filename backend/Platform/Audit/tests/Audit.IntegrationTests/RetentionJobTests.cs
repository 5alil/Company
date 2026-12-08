using Audit.Application.Features.Retention;
using Audit.Domain.AuditRecords;
using Audit.Infrastructure.BackgroundJobs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using static Audit.IntegrationTests.SqliteAuditDatabase;

namespace Audit.IntegrationTests;

/// <summary>The retention job (docs/AUDIT-PLAN.md §11) against a real database: the real batched <c>DELETE</c>.</summary>
public sealed class RetentionJobTests : IDisposable
{
    private readonly SqliteAuditDatabase _db = new();

    [Fact]
    public async Task The_job_deletes_records_older_than_the_configured_days_in_batches_and_keeps_the_rest()
    {
        var expired = Enumerable.Range(1, 23).Select(i => Change($"old-{i}", Now.AddDays(-31).AddHours(-i))).ToList();
        var atCutoff = Change("at-cutoff", Now.AddDays(-30));
        var justInside = Change("just-inside", Now.AddDays(-30).AddSeconds(1));
        var recent = Security(Now.AddHours(-1));
        await _db.AddAsync([.. expired, atCutoff, justInside, recent]);

        var job = new AuditRetentionJob(
            _db.Services.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new AuditRetentionOptions { Days = 30, BatchSize = 5, Interval = TimeSpan.FromHours(1) }),
            TimeProvider.System,
            NullLogger<AuditRetentionJob>.Instance);

        await ((IHostedService)job).StartAsync(default);
        var remaining = await WaitForAsync(ids => ids.Count == 3);
        await ((IHostedService)job).StopAsync(default);

        Assert.Equal(
            new[] { atCutoff.Id, justInside.Id, recent.Id }.Select(id => id.Value).Order(),
            remaining.Select(id => id.Value).Order());
    }

    [Fact]
    public async Task A_batch_deletes_at_most_the_batch_size_and_the_oldest_first()
    {
        var records = Enumerable.Range(1, 4).Select(i => Change($"r-{i}", Now.AddDays(-10 - i))).ToList();
        await _db.AddAsync(records);

        using var scope = _db.Services.CreateScope();
        var purger = scope.ServiceProvider.GetRequiredService<IExpiredRecordsPurger>();
        var deleted = await purger.DeleteBatchAsync(Now.AddDays(-5), 3, default);

        Assert.Equal(3, deleted);
        Assert.Equal(new[] { records[0].Id }, await _db.IdsAsync());
    }

    [Fact]
    public async Task Nothing_newer_than_the_cutoff_is_touched()
    {
        var records = Enumerable.Range(0, 10).Select(i => Change($"r-{i}", Now.AddDays(-i))).ToList();
        await _db.AddAsync(records);

        using var scope = _db.Services.CreateScope();
        var deleted = await scope.ServiceProvider.GetRequiredService<IExpiredRecordsPurger>()
            .DeleteBatchAsync(Now.AddDays(-9), 100, default);

        Assert.Equal(0, deleted);
        Assert.Equal(10, (await _db.IdsAsync()).Count);
    }

    [Fact]
    public void Settings_outside_the_allowed_range_stop_the_start()
    {
        var services = new ServiceCollection();
        services.AddOptions<AuditRetentionOptions>()
            .Configure(o => o.Interval = TimeSpan.FromSeconds(5))
            .Validate(o => o.IsValid(), "invalid");

        using var provider = services.BuildServiceProvider();

        Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IOptions<AuditRetentionOptions>>().Value);
        Assert.False(new AuditRetentionOptions { Days = 0 }.IsValid());
        Assert.False(new AuditRetentionOptions { BatchSize = 200_000 }.IsValid());
        Assert.True(new AuditRetentionOptions().IsValid());
    }

    public void Dispose() => _db.Dispose();

    private async Task<List<AuditRecordId>> WaitForAsync(Func<List<AuditRecordId>, bool> done)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (true)
        {
            var ids = await _db.IdsAsync();
            if (done(ids) || DateTime.UtcNow > deadline)
            {
                return ids;
            }

            await Task.Delay(50);
        }
    }
}

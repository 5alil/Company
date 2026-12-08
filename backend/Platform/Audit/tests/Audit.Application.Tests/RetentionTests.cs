using Audit.Application.Features.Retention;
using Audit.Application.Features.Retention.Commands.PurgeExpiredRecords;
using Audit.Domain.RetentionPolicies;

namespace Audit.Application.Tests;

public class RetentionTests
{
    private readonly Fakes _f = new();

    [Fact]
    public void The_default_policy_keeps_two_years_and_a_record_exactly_at_the_cutoff_is_kept()
    {
        var policy = RetentionPolicy.Default;
        var cutoff = policy.CutoffFor(Fakes.T0);

        Assert.Equal(730, policy.Days);
        Assert.Equal(Fakes.T0.AddDays(-730), cutoff);
        Assert.False(policy.IsExpired(cutoff, Fakes.T0));
        Assert.True(policy.IsExpired(cutoff.AddTicks(-1), Fakes.T0));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void A_policy_keeps_records_at_least_one_day(int days) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => RetentionPolicy.ForDays(days));

    [Fact]
    public async Task Only_records_older_than_the_cutoff_are_deleted_in_batches_until_none_are_left()
    {
        var purger = new InMemoryPurger(_f);
        var old = Enumerable.Range(1, 7).Select(i => _f.AddDataChange("Sales", "Customer", $"old-{i}", Fakes.T0.AddDays(-31).AddMinutes(-i))).ToList();
        var atCutoff = _f.AddDataChange("Sales", "Customer", "at-cutoff", Fakes.T0.AddDays(-30));
        var recent = _f.AddSecurity("SignInFailed", Fakes.T0.AddDays(-1));
        var handler = new PurgeExpiredRecordsCommandHandler(purger, _f.Clock);

        var result = await handler.Handle(new PurgeExpiredRecordsCommand(RetentionPolicy.ForDays(30), BatchSize: 3), default);

        Assert.Equal((Fakes.T0.AddDays(-30), 7, 3), (result.CutoffUtc, result.Deleted, result.Batches));
        Assert.Equal(new[] { 3, 3, 1 }, purger.Calls);
        Assert.Equal(new[] { atCutoff.Id, recent.Id }, purger.Remaining.Select(r => r.Id));
        Assert.DoesNotContain(purger.Remaining, r => old.Contains(r));
    }

    [Fact]
    public async Task A_run_with_nothing_to_delete_makes_one_call_and_deletes_nothing()
    {
        var purger = new InMemoryPurger(_f);
        _f.AddDataChange("Inventory", "Warehouse", "w1", Fakes.T0.AddDays(-729));

        var result = await new PurgeExpiredRecordsCommandHandler(purger, _f.Clock)
            .Handle(new PurgeExpiredRecordsCommand(RetentionPolicy.Default, 5_000), default);

        Assert.Equal((0, 0), (result.Deleted, result.Batches));
        Assert.Equal(new[] { 0 }, purger.Calls);
        Assert.Single(purger.Remaining);
    }

    /// <summary>Deletes from the fake store with the same rule as the Oracle purger: strictly before the cutoff, oldest first.</summary>
    private sealed class InMemoryPurger(Fakes f) : IExpiredRecordsPurger
    {
        private readonly HashSet<Domain.AuditRecords.AuditRecordId> _deleted = [];

        public List<int> Calls { get; } = [];

        public IReadOnlyList<Domain.AuditRecords.AuditRecord> Remaining => [.. f.Records.All.Where(r => !_deleted.Contains(r.Id))];

        public Task<int> DeleteBatchAsync(DateTime cutoffUtc, int batchSize, CancellationToken cancellationToken)
        {
            var batch = Remaining.Where(r => r.OccurredAtUtc < cutoffUtc).OrderBy(r => r.OccurredAtUtc).Take(batchSize).ToList();
            batch.ForEach(r => _deleted.Add(r.Id));
            Calls.Add(batch.Count);
            return Task.FromResult(batch.Count);
        }
    }
}

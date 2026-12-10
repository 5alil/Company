using BB.Application.Idempotency;
using BB.Infrastructure.Idempotency;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace BB.Messaging.Tests;

/// <summary>IDEMPOTENCY_KEYS under a test-only name, in the connection user's schema, created and dropped by the test.</summary>
public sealed class OracleIdempotencyDbContext(DbContextOptions<OracleIdempotencyDbContext> options) : DbContext(options)
{
    public const string Table = "TEST_IDEMPOTENCY_KEYS";

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfiguration(new IdempotencyRecordConfiguration());
        modelBuilder.Entity<IdempotencyRecord>(b =>
        {
            b.ToTable(Table);
            b.HasKey(r => r.KeyHash).HasName("PK_" + Table);
            b.HasIndex(r => r.ExpiresAtUtc).HasDatabaseName("IX_" + Table + "_EXP");
        });
    }
}

/// <summary>Round-3 B-03: the same key sent by several pods at once, on Oracle (the real primary key).</summary>
public sealed class IdempotencyStoreOracleTests : IAsyncLifetime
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
        services.AddDbContext<OracleIdempotencyDbContext>(o => o.UseOracle(connectionString));
        _provider = services.BuildServiceProvider();

        await DropTableAsync();
        await using var scope = Provider.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<OracleIdempotencyDbContext>().GetService<IRelationalDatabaseCreator>().CreateTablesAsync();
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
    public async Task Of_many_claims_at_once_exactly_one_wins_and_the_rest_wait()
    {
        var pods = Enumerable.Range(0, 8).Select(_ => Store()).ToArray();

        var claims = await Task.WhenAll(pods.Select(pod => pod.ClaimAsync("same-key", "fp", default)));

        Assert.Single(claims, c => c.Status == IdempotencyClaimStatus.Claimed);
        Assert.All(claims.Where(c => c.Status != IdempotencyClaimStatus.Claimed), c => Assert.Equal(IdempotencyClaimStatus.InProgress, c.Status));
    }

    [OracleFact]
    public async Task A_completed_key_returns_its_response_with_the_body_intact()
    {
        var store = Store();
        var body = Enumerable.Range(0, 10_000).Select(i => (byte)i).ToArray();
        Assert.Equal(IdempotencyClaimStatus.Claimed, (await store.ClaimAsync("done-key", "fp", default)).Status);

        await store.CompleteAsync("done-key", new IdempotentResponse(201, "application/json", "/things/1", body), default);
        var again = await Store().ClaimAsync("done-key", "fp", default);

        Assert.Equal(IdempotencyClaimStatus.Completed, again.Status);
        Assert.Equal(201, again.Response!.StatusCode);
        Assert.Equal("/things/1", again.Response.Location);
        Assert.Equal(body, again.Response.Body);
        Assert.Equal(IdempotencyClaimStatus.Mismatch, (await store.ClaimAsync("done-key", "other", default)).Status);
    }

    private EfIdempotencyStore<OracleIdempotencyDbContext> Store() =>
        new(Provider.GetRequiredService<IServiceScopeFactory>(), TimeProvider.System, Options.Create(new IdempotencyOptions()));

    private async Task DropTableAsync()
    {
        await using var scope = Provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OracleIdempotencyDbContext>();
        // Constant test table name, not input.
        var drop = $"BEGIN EXECUTE IMMEDIATE 'DROP TABLE {OracleIdempotencyDbContext.Table} PURGE'; EXCEPTION WHEN OTHERS THEN IF SQLCODE != -942 THEN RAISE; END IF; END;";
        await db.Database.ExecuteSqlRawAsync(drop);
    }
}

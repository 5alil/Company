using Microsoft.EntityFrameworkCore;
using Oracle.EntityFrameworkCore.Infrastructure;
using Sales.Application.Features.Customers.Queries;
using Sales.Domain.Customers;
using Sales.Infrastructure.Persistence;
using Sales.Infrastructure.Persistence.ReadModels;

namespace Sales.IntegrationTests;

/// <summary>A <see cref="FactAttribute"/> that runs only when <c>COMPANY_ORACLE_TEST_CONNECTION</c> names the SALES schema user.</summary>
public sealed class SalesOracleFactAttribute : FactAttribute
{
    public const string Variable = "COMPANY_ORACLE_TEST_CONNECTION";

    public SalesOracleFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(Variable)))
        {
            Skip = $"Set {Variable} to the SALES user's Oracle connection string (schema migrated) to run the Oracle customer list tests.";
        }
    }
}

/// <summary>
/// Round-3 item 4: the customer list on Oracle (keyset pages, prefix search, optional count), on rows the test adds to
/// SALES.CUSTOMERS and removes afterwards. Every query filters on the test's own prefix, so other rows do not matter.
/// </summary>
public sealed class CustomerReadStoreOracleTests : IAsyncLifetime
{
    private const string Prefix = "ZZRT3 ";
    private const string Domain = "@roundthree.invalid";
    private const int Rows = 60;

    private string? _connectionString;

    public async Task InitializeAsync()
    {
        _connectionString = Environment.GetEnvironmentVariable(SalesOracleFactAttribute.Variable);
        if (string.IsNullOrWhiteSpace(_connectionString))
        {
            return;
        }

        await using var db = Db();
        await RemoveTestRowsAsync(db);
        var now = DateTime.UtcNow;
        // Names repeat in pairs, so the email decides the order inside a pair (the cursor's second key).
        db.Customers.AddRange(Enumerable.Range(0, Rows).Select(i =>
            Customer.Create($"{Prefix}{i / 2:000}", $"rt3-{i:000}{Domain}", $"+999 7{i:000}", null, now).Value));
        await db.SaveChangesAsync();
    }

    public async Task DisposeAsync()
    {
        if (!string.IsNullOrWhiteSpace(_connectionString))
        {
            await using var db = Db();
            await RemoveTestRowsAsync(db);
        }
    }

    [SalesOracleFact]
    public async Task Walking_the_pages_returns_every_row_once_in_name_then_email_order()
    {
        await using var db = Db();
        var store = new CustomerReadStore(db);
        var seen = new List<(string Name, string Email)>();
        CustomerCursor? cursor = null;
        int? total = null;
        var pages = 0;

        do
        {
            var page = await store.ListAsync(Prefix.ToLowerInvariant(), cursor, 7, includeTotal: pages == 0, default);
            total ??= page.TotalCount;
            if (pages > 0)
            {
                Assert.Null(page.TotalCount);
            }

            seen.AddRange(page.Items.Select(c => (c.Name, c.Email)));
            cursor = page.NextCursor is { } next ? CustomerCursor.TryDecode(next) : null;
            pages++;
        }
        while (cursor is not null && pages < 50);

        Assert.Equal(Rows, total);
        Assert.Equal(Rows, seen.Count);
        Assert.Equal(Rows, seen.Distinct().Count());
        Assert.Equal(seen.OrderBy(r => r.Name, StringComparer.Ordinal).ThenBy(r => r.Email, StringComparer.Ordinal), seen);
        Assert.Equal((Rows + 6) / 7, pages);
    }

    [SalesOracleFact]
    public async Task Search_matches_the_start_of_name_email_or_phone()
    {
        await using var db = Db();
        var store = new CustomerReadStore(db);

        var byName = await store.ListAsync("zzrt3 01", null, 100, includeTotal: true, default);
        var byEmail = await store.ListAsync("RT3-05", null, 100, includeTotal: true, default);
        var byPhone = await store.ListAsync("+999 70", null, 100, includeTotal: true, default);
        var inTheMiddle = await store.ListAsync("roundthree", null, 100, includeTotal: true, default);

        Assert.Equal(20, byName.TotalCount);   // names 010-019, two rows each
        Assert.Equal(10, byEmail.TotalCount);  // rt3-050 .. rt3-059
        Assert.Equal(Rows, byPhone.TotalCount);
        Assert.Equal(0, inTheMiddle.TotalCount);
        Assert.All(byName.Items, c => Assert.StartsWith(Prefix + "01", c.Name, StringComparison.Ordinal));
    }

    [SalesOracleFact]
    public async Task A_cursor_round_trips_and_a_forged_one_is_refused()
    {
        var cursor = new CustomerCursor("ZZRT3 001", "rt3-002" + Domain);

        Assert.Equal(cursor, CustomerCursor.TryDecode(cursor.Encode()));
        Assert.Null(CustomerCursor.TryDecode("not-a-cursor"));
        Assert.Null(CustomerCursor.TryDecode("e30")); // "{}"

        await using var db = Db();
        var page = await new CustomerReadStore(db).ListAsync(Prefix.ToLowerInvariant(), cursor, 3, includeTotal: false, default);
        Assert.Equal(["rt3-003" + Domain, "rt3-004" + Domain, "rt3-005" + Domain], page.Items.Select(c => c.Email));
    }

    private SalesDbContext Db() => new(new DbContextOptionsBuilder<SalesDbContext>()
        .UseOracle(_connectionString, o => o.UseOracleSQLCompatibility(OracleSQLCompatibility.DatabaseVersion23))
        .Options);

    private static Task RemoveTestRowsAsync(SalesDbContext db) =>
        db.Database.ExecuteSqlRawAsync("DELETE FROM \"SALES\".\"CUSTOMERS\" WHERE \"EMAIL\" LIKE '%" + Domain + "'");
}

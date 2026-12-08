using System.Diagnostics;
using System.Text.Json;
using Audit.Contracts;
using Audit.Contracts.Events;
using BB.Application.Security;
using BB.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Platform.Audit.Client.Capture;
using Platform.Audit.Client.Configuration;
using Platform.Audit.Client.Outbox;

namespace Platform.Audit.Client.Tests;

/// <summary>
/// <see cref="AuditSaveChangesInterceptor"/> on a real (SQLite) database: the entry goes into the outbox of the same
/// transaction, with the actor and the request's trace id; a rolled-back or failed save leaves no entry.
/// </summary>
public sealed class AuditSaveChangesInterceptorTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 12, 8, 10, 0, 0, DateTimeKind.Utc);
    private static readonly Guid AdminId = Guid.Parse("5d9a1f4e-0b6c-4c35-9f1e-0d7c2b8a6e11");

    private readonly ShopDatabase _database = new();

    public void Dispose() => _database.Dispose();

    [Fact]
    public void Saved_change_puts_one_entry_in_the_outbox_with_the_user_and_trace_id()
    {
        using var activity = new Activity("PUT /customers/{id}").SetIdFormat(ActivityIdFormat.W3C).Start();
        using var context = _database.Open(Interceptor(new FakeCurrentUser(AdminId, "Mona Admin")));
        var customer = new Customer { Name = "Al Noor Trading", Phone = "1", Address = new Address { City = "Riyadh" } };
        context.Customers.Add(customer);
        context.SaveChanges();

        using var check = _database.Open();
        var message = Assert.Single(check.Outbox.ToList());
        Assert.Equal(Topics.Entries, message.Topic);
        Assert.Equal(nameof(AuditEntryRecorded), message.EventType);
        Assert.Equal($"Sales/Customer/{customer.Id.Value}", message.MessageKey);

        var entry = JsonSerializer.Deserialize<AuditEntryRecorded>(message.Payload, MessageHeaders.JsonOptions)!;
        Assert.Equal("Sales", entry.Service);
        Assert.Equal("Customer", entry.EntityType);
        Assert.Equal(customer.Id.Value.ToString(), entry.EntityId);
        Assert.Equal("Al Noor Trading", entry.EntityLabel);
        Assert.Equal(AuditOperations.Created, entry.Operation);
        Assert.Equal(AuditActor.ForUser(AdminId, "Mona Admin"), entry.Actor);
        Assert.Equal(activity.TraceId.ToHexString(), entry.CorrelationId);
        Assert.Equal(Now, entry.OccurredAtUtc);
        Assert.Contains(new AuditPropertyChange("Phone", null, "1"), entry.Changes);
    }

    [Fact]
    public void Change_with_no_signed_in_user_is_recorded_as_the_service()
    {
        using var context = _database.Open(Interceptor(user: null));
        context.Roles.Add(new Role { Name = "Viewer" });
        context.SaveChanges();

        using var check = _database.Open();
        var entry = JsonSerializer.Deserialize<AuditEntryRecorded>(check.Outbox.Single().Payload, MessageHeaders.JsonOptions)!;
        Assert.Equal(AuditActor.ForSystem("Sales"), entry.Actor);
    }

    [Fact]
    public void Save_without_audited_changes_adds_nothing_to_the_outbox()
    {
        using var context = _database.Open(Interceptor(new FakeCurrentUser(AdminId, "Mona Admin")));
        context.Notes.Add(new Note { Text = "not audited" });
        context.SaveChanges();

        using var check = _database.Open();
        Assert.Empty(check.Outbox.ToList());
    }

    [Fact]
    public void Rolled_back_save_produces_no_outbox_entry()
    {
        using (var context = _database.Open(Interceptor(new FakeCurrentUser(AdminId, "Mona Admin"))))
        {
            using var transaction = context.Database.BeginTransaction();
            context.Customers.Add(new Customer { Name = "Rolled Back", Phone = "1" });
            context.SaveChanges();
            transaction.Rollback();
        }

        using var check = _database.Open();
        Assert.Empty(check.Customers.ToList());
        Assert.Empty(check.Outbox.ToList());
    }

    [Fact]
    public void Failed_save_leaves_no_entry_and_a_retry_records_the_change_once()
    {
        using (var seed = _database.Open())
        {
            seed.Customers.Add(new Customer { Name = "Taken", Phone = "1" });
            seed.SaveChanges();
        }

        using var context = _database.Open(Interceptor(new FakeCurrentUser(AdminId, "Mona Admin")));
        var customer = new Customer { Name = "Taken", Phone = "2" };
        context.Customers.Add(customer);
        Assert.Throws<DbUpdateException>(() => context.SaveChanges()); // unique name

        using (var check = _database.Open())
        {
            Assert.Empty(check.Outbox.ToList());
        }

        customer.Name = "Free";
        context.SaveChanges();

        using var after = _database.Open();
        var entry = JsonSerializer.Deserialize<AuditEntryRecorded>(after.Outbox.Single().Payload, MessageHeaders.JsonOptions)!;
        Assert.Equal("Free", entry.EntityLabel);
    }

    [Fact]
    public void Context_without_an_outbox_is_refused()
    {
        using var context = new DbContext(new DbContextOptionsBuilder().UseSqlite("DataSource=:memory:").Options);
        var entry = new AuditEntryRecorded(Guid.NewGuid(), "Sales", "Customer", "1", null, AuditOperations.Created, [],
            AuditActor.ForSystem("Sales"), null, Now);

        var error = Assert.Throws<InvalidOperationException>(() => new AuditOutboxWriter().Write(context, entry));
        Assert.Contains("no outbox", error.Message, StringComparison.Ordinal);
    }

    private static AuditSaveChangesInterceptor Interceptor(ICurrentUser? user)
    {
        var services = new ServiceCollection();
        if (user is not null)
        {
            services.AddSingleton(user);
        }

        return new AuditSaveChangesInterceptor(
            new ChangeExtractor(),
            new AuditOutboxWriter(),
            Options.Create(new AuditClientOptions { ServiceName = "Sales" }),
            new FixedTime(Now),
            services.BuildServiceProvider());
    }

    private sealed class FakeCurrentUser(Guid userId, string name) : ICurrentUser
    {
        public bool IsAuthenticated => true;

        public Guid? UserId => userId;

        public string? Name => name;

        public string? Email => null;

        public string? UserName => null;

        public string? SessionId => null;
    }

    private sealed class FixedTime(DateTime utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(utcNow);
    }
}

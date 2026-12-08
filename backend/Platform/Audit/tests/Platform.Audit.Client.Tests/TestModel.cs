using BB.Messaging.Outbox;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Platform.Audit.Client.Configuration;

namespace Platform.Audit.Client.Tests;

// A small shop model that has every shape the extractor handles: a strongly-typed id, a complex type (Email), an owned
// type (Address), an enum stored as text, a [NotAudited] property, a non-owned child collection (Order.Lines), an owned
// collection declared fluently (Role.Permissions), a [NotAudited] owned credential, and an entity that is not audited.

public readonly record struct CustomerId(Guid Value)
{
    public static CustomerId New() => new(Guid.NewGuid());
}

public sealed record Email(string Value);

public enum CustomerStatus
{
    Active,
    Blocked,
}

public sealed class Address
{
    public string City { get; set; } = string.Empty;

    public string? Street { get; set; }
}

[Auditable(Label = nameof(Name))]
public sealed class Customer
{
    public CustomerId Id { get; init; } = CustomerId.New();

    public string Name { get; set; } = string.Empty;

    public string Phone { get; set; } = string.Empty;

    public Email Email { get; set; } = new("a@b.c");

    public CustomerStatus Status { get; set; }

    public Address Address { get; set; } = new();

    public string? Comment { get; set; }

    [NotAudited]
    public string? InternalNotes { get; set; }

    public DateTime CreatedAtUtc { get; init; }
}

[Auditable(Label = nameof(Number))]
public sealed class Order
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public string Number { get; set; } = string.Empty;

    public List<OrderLine> Lines { get; } = [];
}

public sealed class OrderLine
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public Guid OrderId { get; set; }

    public string Product { get; set; } = string.Empty;

    public int Quantity { get; set; }

    public decimal Price { get; set; }
}

// Audited through the fluent API (as the services do), not an attribute.
public sealed class Role
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public string Name { get; set; } = string.Empty;

    public List<RolePermission> PermissionEntries { get; } = [];
}

public sealed class RolePermission
{
    public string Code { get; set; } = string.Empty;
}

[Auditable(Label = nameof(UserName))]
public sealed class User
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public string UserName { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public Credential? Credential { get; set; }
}

[NotAudited]
public sealed class Credential
{
    public string PasswordHash { get; set; } = string.Empty;

    public int FailedAttempts { get; set; }
}

/// <summary>Not marked: never recorded.</summary>
public sealed class Note
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public string Text { get; set; } = string.Empty;
}

public sealed class ShopContext(DbContextOptions<ShopContext> options) : DbContext(options)
{
    public DbSet<Customer> Customers => Set<Customer>();

    public DbSet<Order> Orders => Set<Order>();

    public DbSet<Role> Roles => Set<Role>();

    public DbSet<User> Users => Set<User>();

    public DbSet<Note> Notes => Set<Note>();

    public DbSet<OutboxMessage> Outbox => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Customer>(customer =>
        {
            customer.Property(c => c.Id).HasConversion(id => id.Value, value => new CustomerId(value)).ValueGeneratedNever();
            customer.HasIndex(c => c.Name).IsUnique();
            customer.ComplexProperty(c => c.Email, email => email.Property(e => e.Value).HasColumnName("EMAIL"));
            customer.Property(c => c.Status).HasConversion<string>();
            customer.OwnsOne(c => c.Address);
        });

        modelBuilder.Entity<Order>(order =>
        {
            order.Property(o => o.Id).ValueGeneratedNever();
            order.HasMany(o => o.Lines).WithOne().HasForeignKey(l => l.OrderId).IsRequired().OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<OrderLine>().Property(l => l.Id).ValueGeneratedNever();

        modelBuilder.Entity<Role>(role =>
        {
            role.IsAuditable(r => r.Name);
            role.Property(r => r.Id).ValueGeneratedNever();
            role.OwnsMany(r => r.PermissionEntries, permission =>
            {
                permission.WithOwner().HasForeignKey("RoleId");
                permission.HasKey("RoleId", nameof(RolePermission.Code));
            });
            role.Navigation(r => r.PermissionEntries).HasAuditName("Permissions");
        });

        modelBuilder.Entity<User>(user =>
        {
            user.Property(u => u.Id).ValueGeneratedNever();
            user.OwnsOne(u => u.Credential);
        });

        modelBuilder.Entity<Note>().Property(n => n.Id).ValueGeneratedNever();
        modelBuilder.ApplyConfiguration(new OutboxMessageConfiguration());
    }
}

/// <summary>An in-memory SQLite database with the shop schema; each context opened on it shares the data.</summary>
public sealed class ShopDatabase : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public ShopDatabase()
    {
        _connection.Open();
        using var context = Open();
        context.Database.EnsureCreated();
    }

    public ShopContext Open(params Microsoft.EntityFrameworkCore.Diagnostics.IInterceptor[] interceptors) =>
        new(new DbContextOptionsBuilder<ShopContext>().UseSqlite(_connection).AddInterceptors(interceptors).Options);

    public void Dispose() => _connection.Dispose();
}

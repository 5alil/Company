using Microsoft.EntityFrameworkCore;
using Sales.Domain.Customers;

namespace Sales.Infrastructure.Persistence;

/// <summary>EF Core DbContext of the Sales service. Every table lives in the SALES schema.</summary>
public sealed class SalesDbContext(DbContextOptions<SalesDbContext> options) : DbContext(options)
{
    public const string Schema = "SALES";

    public DbSet<Customer> Customers => Set<Customer>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SalesDbContext).Assembly);
    }
}

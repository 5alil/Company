using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sales.Domain.Customers;
using Sales.Domain.Shared.ValueObjects;

namespace Sales.Infrastructure.Persistence.Configurations;

/// <summary>Maps the Customer aggregate to SALES.CUSTOMERS (upper-case names: Oracle's unquoted convention).</summary>
internal sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable("CUSTOMERS");

        builder.HasKey(c => c.Id).HasName("PK_CUSTOMERS");
        builder.Property(c => c.Id)
            .HasColumnName("ID")
            .HasConversion(id => id.Value, value => new CustomerId(value))
            .ValueGeneratedNever();

        builder.Property(c => c.Name).HasColumnName("NAME").HasMaxLength(CustomerErrors.NameMaxLength).IsRequired();

        builder.ComplexProperty(c => c.Email, email =>
            email.Property(e => e.Value).HasColumnName("EMAIL").HasMaxLength(Email.MaxLength).IsRequired());

        builder.Property(c => c.Phone).HasColumnName("PHONE").HasMaxLength(CustomerErrors.PhoneMaxLength).IsRequired();
        // Oracle TIMESTAMP has no time zone: values are stored as UTC and marked as UTC when read back.
        builder.Property(c => c.CreatedAtUtc).HasColumnName("CREATED_AT_UTC")
            .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
        builder.Property(c => c.UpdatedAtUtc).HasColumnName("UPDATED_AT_UTC")
            .HasConversion(v => v, v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);

        builder.Ignore(c => c.DomainEvents);
    }
}

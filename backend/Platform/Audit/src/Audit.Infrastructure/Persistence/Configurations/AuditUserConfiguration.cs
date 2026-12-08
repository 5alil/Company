using Audit.Domain.AuditUsers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Audit.Infrastructure.Persistence.Configurations;

/// <summary>Maps the copy of Identity's users to USERS.</summary>
internal sealed class AuditUserConfiguration : IEntityTypeConfiguration<AuditUser>
{
    public void Configure(EntityTypeBuilder<AuditUser> builder)
    {
        builder.ToTable("USERS");

        builder.HasKey(u => u.Id).HasName("PK_USERS");
        builder.Property(u => u.Id).HasColumnName("ID").HasConversion(id => id.Value, value => new AuditUserId(value)).ValueGeneratedNever();
        builder.Property(u => u.UserName).HasColumnName("USER_NAME").HasMaxLength(AuditUser.UserNameMaxLength).IsRequired();
        builder.HasIndex(u => u.UserName).HasDatabaseName("IX_USERS_USER_NAME");
        builder.Property(u => u.Email).HasColumnName("EMAIL").HasMaxLength(AuditUser.EmailMaxLength).IsRequired();
        builder.Property(u => u.DisplayName).HasColumnName("DISPLAY_NAME").HasMaxLength(AuditUser.DisplayNameMaxLength).IsRequired();
        builder.Property(u => u.IsActive).HasColumnName("IS_ACTIVE");
        builder.Property(u => u.LastEventAtUtc).HasColumnName("LAST_EVENT_AT_UTC").HasConversion(v => v, v => Utc.As(v));
        builder.Ignore(u => u.Name);
        builder.Ignore(u => u.DomainEvents);
    }
}

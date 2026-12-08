using AuthZ.Domain.PermissionCatalog.ValueObjects;
using AuthZ.Domain.Roles;
using AuthZ.Domain.Roles.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AuthZ.Infrastructure.Persistence.Configurations;

/// <summary>Maps the Role aggregate to ROLES and its permission codes to ROLE_PERMISSIONS.</summary>
internal sealed class RoleConfiguration : IEntityTypeConfiguration<Role>
{
    public void Configure(EntityTypeBuilder<Role> builder)
    {
        builder.ToTable("ROLES");

        builder.HasKey(r => r.Id).HasName("PK_ROLES");
        builder.Property(r => r.Id).HasColumnName("ID").HasConversion(id => id.Value, value => new RoleId(value)).ValueGeneratedNever();

        builder.Property(r => r.Name).HasColumnName("NAME").HasMaxLength(RoleName.MaxLength).IsRequired();
        builder.Property(r => r.NormalizedName).HasColumnName("NORMALIZED_NAME").HasMaxLength(RoleName.MaxLength).IsRequired();
        builder.HasIndex(r => r.NormalizedName).IsUnique().HasDatabaseName("UX_ROLES_NORMALIZED_NAME");
        builder.Property(r => r.Description).HasColumnName("DESCRIPTION").HasMaxLength(RoleErrors.DescriptionMaxLength);
        builder.Property(r => r.IsSystem).HasColumnName("IS_SYSTEM");
        builder.Property(r => r.CreatedAtUtc).HasColumnName("CREATED_AT_UTC").HasConversion(v => v, v => Utc.As(v));
        builder.Property(r => r.UpdatedAtUtc).HasColumnName("UPDATED_AT_UTC").HasConversion(v => v, v => Utc.As(v));
        builder.Ignore(r => r.Permissions);

        builder.OwnsMany(r => r.PermissionEntries, permission =>
        {
            permission.ToTable("ROLE_PERMISSIONS");
            permission.Property<RoleId>("RoleId").HasColumnName("ROLE_ID").HasConversion(id => id.Value, value => new RoleId(value));
            permission.WithOwner().HasForeignKey("RoleId").HasConstraintName("FK_ROLE_PERMISSIONS_ROLE");
            permission.Property(p => p.PermissionCode).HasColumnName("PERMISSION_CODE").HasMaxLength(PermissionCode.MaxLength);
            permission.HasKey("RoleId", nameof(RolePermission.PermissionCode)).HasName("PK_ROLE_PERMISSIONS");
        });
        builder.Navigation(r => r.PermissionEntries).HasField("_permissions");
    }
}

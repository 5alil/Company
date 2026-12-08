using AuthZ.Domain.PermissionCatalog;
using AuthZ.Domain.PermissionCatalog.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Catalog = AuthZ.Domain.PermissionCatalog.PermissionCatalog;

namespace AuthZ.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps a service's catalog to PERMISSION_SERVICES (one row per service: last manifest) and its permissions to
/// PERMISSIONS (one row per code; codes are unique across services because they start with the service name).
/// </summary>
internal sealed class PermissionCatalogConfiguration : IEntityTypeConfiguration<Catalog>
{
    public void Configure(EntityTypeBuilder<Catalog> builder)
    {
        builder.ToTable("PERMISSION_SERVICES");

        builder.HasKey(c => c.Id).HasName("PK_PERMISSION_SERVICES");
        builder.Property(c => c.Id).HasColumnName("SERVICE").HasMaxLength(PermissionCatalogErrors.ServiceMaxLength).ValueGeneratedNever();
        builder.Ignore(c => c.Service);

        builder.Property(c => c.ManifestVersion).HasColumnName("MANIFEST_VERSION").HasMaxLength(PermissionCatalogErrors.VersionMaxLength).IsRequired();
        builder.Property(c => c.ManifestPublishedAtUtc).HasColumnName("MANIFEST_PUBLISHED_AT_UTC").HasConversion(v => v, v => Utc.As(v));
        builder.Property(c => c.LastManifestReceivedAtUtc).HasColumnName("LAST_MANIFEST_RECEIVED_AT_UTC").HasConversion(v => v, v => Utc.As(v));

        builder.OwnsMany(c => c.Permissions, permission =>
        {
            permission.ToTable("PERMISSIONS");
            permission.WithOwner().HasForeignKey("Service").HasConstraintName("FK_PERMISSIONS_SERVICE");
            permission.Property<string>("Service").HasColumnName("SERVICE").HasMaxLength(PermissionCatalogErrors.ServiceMaxLength);

            permission.HasKey(p => p.Code).HasName("PK_PERMISSIONS");
            permission.Property(p => p.Code).HasColumnName("CODE").HasMaxLength(PermissionCode.MaxLength);
            permission.Property(p => p.DisplayNameEn).HasColumnName("DISPLAY_NAME_EN").HasMaxLength(PermissionCatalogErrors.DisplayNameMaxLength).IsRequired();
            permission.Property(p => p.DisplayNameAr).HasColumnName("DISPLAY_NAME_AR").HasMaxLength(PermissionCatalogErrors.DisplayNameMaxLength).IsRequired();
            permission.Property(p => p.DescriptionEn).HasColumnName("DESCRIPTION_EN").HasMaxLength(PermissionCatalogErrors.DescriptionMaxLength);
            permission.Property(p => p.DescriptionAr).HasColumnName("DESCRIPTION_AR").HasMaxLength(PermissionCatalogErrors.DescriptionMaxLength);
            permission.Property(p => p.IsDeprecated).HasColumnName("IS_DEPRECATED");
            permission.Property(p => p.DeprecatedAtUtc).HasColumnName("DEPRECATED_AT_UTC").HasConversion(v => v, v => Utc.As(v));
            permission.Property(p => p.LastSeenVersion).HasColumnName("LAST_SEEN_VERSION").HasMaxLength(PermissionCatalogErrors.VersionMaxLength).IsRequired();
            permission.HasIndex("Service").HasDatabaseName("IX_PERMISSIONS_SERVICE");
        });
    }
}

/// <summary>Oracle TIMESTAMP has no time zone: values are stored as UTC and marked as UTC when read back.</summary>
internal static class Utc
{
    public static DateTime As(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);

    public static DateTime? As(DateTime? value) => value.HasValue ? DateTime.SpecifyKind(value.Value, DateTimeKind.Utc) : value;
}

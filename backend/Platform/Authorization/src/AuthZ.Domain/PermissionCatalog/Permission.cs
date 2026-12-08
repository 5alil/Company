namespace AuthZ.Domain.PermissionCatalog;

/// <summary>
/// Entity of the PermissionCatalog aggregate: one permission a service declared, with the names the admin console shows.
/// A permission that a later manifest no longer lists is <see cref="IsDeprecated"/>, never deleted, so roles that still
/// hold it can be reviewed first.
/// </summary>
public sealed class Permission
{
    internal Permission(string code, PermissionDeclaration declaration, string version)
    {
        Code = code;
        Update(declaration, version);
    }

    /// <summary><c>Module.Resource.Action</c>. Unique across all services (the module prefix is the service).</summary>
    public string Code { get; private init; }

    public string DisplayNameEn { get; private set; } = string.Empty;

    public string DisplayNameAr { get; private set; } = string.Empty;

    public string? DescriptionEn { get; private set; }

    public string? DescriptionAr { get; private set; }

    public bool IsDeprecated { get; private set; }

    /// <summary>When the latest manifest stopped listing it; null while it is listed.</summary>
    public DateTime? DeprecatedAtUtc { get; private set; }

    /// <summary>Version of the last manifest that listed it.</summary>
    public string LastSeenVersion { get; private set; } = string.Empty;

    internal void Update(PermissionDeclaration declaration, string version)
    {
        DisplayNameEn = declaration.DisplayNameEn.Trim();
        DisplayNameAr = declaration.DisplayNameAr.Trim();
        DescriptionEn = Normalize(declaration.DescriptionEn);
        DescriptionAr = Normalize(declaration.DescriptionAr);
        LastSeenVersion = version;
        IsDeprecated = false;
        DeprecatedAtUtc = null;
    }

    internal bool Deprecate(DateTime nowUtc)
    {
        if (IsDeprecated)
        {
            return false;
        }

        IsDeprecated = true;
        DeprecatedAtUtc = nowUtc;
        return true;
    }

    private static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

#pragma warning disable CS8618 // Used by EF Core only.
    private Permission()
    {
    }
#pragma warning restore CS8618
}

/// <summary>A permission as a service declares it in its manifest.</summary>
public sealed record PermissionDeclaration(
    string Code, string DisplayNameEn, string DisplayNameAr, string? DescriptionEn = null, string? DescriptionAr = null);

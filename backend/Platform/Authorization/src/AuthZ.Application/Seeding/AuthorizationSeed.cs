namespace AuthZ.Application.Seeding;

/// <summary>
/// Settings of the "AuthZ:Seed" section: who becomes the first administrator, and optional extra roles for them.
/// </summary>
public sealed class AuthorizationSeed
{
    /// <summary>
    /// User name of the administrator seeded by the Identity service (<c>Identity:Seed:UserName</c>). When Identity
    /// registers a local user with this name, Authorization gives them the system role "Platform Administrator" and every
    /// role of <see cref="Roles"/>. Empty: nobody is given a role automatically.
    /// </summary>
    public string AdministratorUserName { get; set; } = string.Empty;

    /// <summary>
    /// Ordinary (editable) roles created once if missing and given to the administrator, e.g. business access for a local
    /// demo. Their permissions are listed explicitly: there are no wildcards.
    /// </summary>
    public List<SeedRole> Roles { get; set; } = [];

    public sealed class SeedRole
    {
        public string Name { get; set; } = string.Empty;

        public string? Description { get; set; }

        public List<string> Permissions { get; set; } = [];
    }
}

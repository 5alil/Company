namespace Identity.Api.OpenIdConnect;

/// <summary>Settings of the "Identity" configuration section (docs/AUTH-PLAN.md §5, §13).</summary>
public sealed class IdentityServerOptions
{
    public const string SectionName = "Identity";

    /// <summary>Token issuer (<c>iss</c>), the same URL services use as JwtBearer Authority. Required.</summary>
    public string Issuer { get; set; } = string.Empty;

    /// <summary>
    /// Page that collects the user name and password (the SPA's sign-in route). The authorization endpoint redirects
    /// there with <c>?returnUrl=</c> when there is no sign-in yet.
    /// </summary>
    public string LoginPageUrl { get; set; } = string.Empty;

    /// <summary>Refuse plain HTTP. Off only for local development.</summary>
    public bool RequireHttps { get; set; } = true;

    public TokenSettings Tokens { get; set; } = new();

    public WebBffClientSettings WebBffClient { get; set; } = new();

    public KeySettings Keys { get; set; } = new();

    public SeedSettings Seed { get; set; } = new();

    /// <summary>Decision D9.</summary>
    public sealed class TokenSettings
    {
        public TimeSpan AccessTokenLifetime { get; set; } = TimeSpan.FromMinutes(15);

        /// <summary>A refresh token unused for this long expires (each refresh issues a new one).</summary>
        public TimeSpan RefreshTokenIdleLifetime { get; set; } = TimeSpan.FromHours(8);

        /// <summary>A session cannot be refreshed beyond this age, however active it is.</summary>
        public TimeSpan SessionAbsoluteLifetime { get; set; } = TimeSpan.FromDays(7);
    }

    /// <summary>The confidential OIDC client used by Web.Bff (code + PKCE, refresh, revoke).</summary>
    public sealed class WebBffClientSettings
    {
        public const string ClientId = "web-bff";

        /// <summary>Required. From a secret store outside development.</summary>
        public string ClientSecret { get; set; } = string.Empty;

        public List<string> RedirectUris { get; set; } = [];

        public List<string> PostLogoutRedirectUris { get; set; } = [];
    }

    /// <summary>
    /// PKCS#12 certificates for signing (JWT, JWKS) and encryption (codes, refresh payloads). Required outside development;
    /// in development OpenIddict creates persistent development certificates when these are empty.
    /// </summary>
    public sealed class KeySettings
    {
        public string SigningCertificatePath { get; set; } = string.Empty;

        public string SigningCertificatePassword { get; set; } = string.Empty;

        public string EncryptionCertificatePath { get; set; } = string.Empty;

        public string EncryptionCertificatePassword { get; set; } = string.Empty;
    }

    /// <summary>First administrator, created only while there is no user at all. Leave the password empty to skip.</summary>
    public sealed class SeedSettings
    {
        public string UserName { get; set; } = "admin";

        public string Email { get; set; } = string.Empty;

        public string DisplayName { get; set; } = "Administrator";

        public string Password { get; set; } = string.Empty;
    }
}

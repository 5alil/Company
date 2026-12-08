namespace Web.Bff.Auth;

/// <summary>
/// Settings of the "BffAuth" section: Web.Bff as the confidential OpenID Connect client <c>web-bff</c> of the Identity
/// service (docs/AUTH-PLAN.md §6). The Identity issuer itself is <c>Authentication:Authority</c> (shared with
/// <c>BB.Security</c>): the back channel (token, revoke, JWKS) goes there directly.
/// </summary>
public sealed class BffAuthOptions
{
    public const string SectionName = "BffAuth";

    public string ClientId { get; set; } = "web-bff";

    /// <summary>Required. From a secret store outside development.</summary>
    public string ClientSecret { get; set; } = string.Empty;

    /// <summary>
    /// The SPA's <c>/auth/callback</c> URLs, exactly as registered in Identity. A <c>returnUrl</c> sent to
    /// <c>/bff/auth/login</c> must be one of them; without one, the first is used.
    /// </summary>
    public List<string> RedirectUris { get; set; } = [];

    /// <summary>
    /// Where the browser is sent to sign in: Identity's authorization endpoint as the browser reaches it, through the
    /// gateway route <c>/identity/connect/authorize</c> (same origin as the SPA). Relative to the SPA's origin.
    /// </summary>
    public string BrowserAuthorizationEndpoint { get; set; } = "/identity/connect/authorize";

    /// <summary>Back-channel endpoints, relative to the authority.</summary>
    public string TokenEndpoint { get; set; } = "connect/token";

    public string RevocationEndpoint { get; set; } = "connect/revoke";

    public string Scope { get; set; } = "openid profile email offline_access company-api";

    /// <summary>Mark the auth cookies <c>Secure</c>. Off only for plain-HTTP local development.</summary>
    public bool SecureCookies { get; set; } = true;

    /// <summary>How long a started sign-in (PKCE verifier + state cookie) stays usable.</summary>
    public TimeSpan AuthorizationRequestLifetime { get; set; } = TimeSpan.FromMinutes(10);

    /// <summary>Lifetime of the refresh cookie; matches Identity's idle refresh lifetime (each refresh renews it).</summary>
    public TimeSpan RefreshCookieLifetime { get; set; } = TimeSpan.FromHours(8);

    /// <summary>
    /// A refresh result is shared with every request that presents the same refresh token within this time (requests
    /// that raced the first one, e.g. two tabs). Identity treats a second use of a refresh token as theft (reuse leeway
    /// zero), so only one refresh per token may ever reach it.
    /// </summary>
    public TimeSpan RefreshSharingWindow { get; set; } = TimeSpan.FromSeconds(15);

    /// <summary>
    /// Phase 2 only: permissions <c>/bff/auth/me</c> reports for every signed-in user, so the SPA shows the screens the
    /// services already allow (they check the token, not permissions, until phase 3). Replaced by the Authorization
    /// service's real permissions in phase 3. An empty list shows the "no access yet" page.
    /// </summary>
    public List<string> InterimPermissions { get; set; } = [];
}

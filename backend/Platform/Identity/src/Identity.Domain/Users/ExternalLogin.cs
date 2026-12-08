namespace Identity.Domain.Users;

/// <summary>
/// Link between a user and an account at an external identity provider (the corporate SSO, OIDC or SAML).
/// (Provider, Subject) is unique: it is how an SSO sign-in finds the internal user. Used from the SSO phase on.
/// </summary>
public sealed class ExternalLogin
{
    internal ExternalLogin(string provider, string subject, DateTime linkedAtUtc)
    {
        Provider = provider;
        Subject = subject;
        LinkedAtUtc = linkedAtUtc;
    }

    /// <summary>Configured provider name, e.g. <c>corp-sso</c>.</summary>
    public string Provider { get; private init; }

    /// <summary>The provider's stable id for the person (OIDC <c>sub</c>, SAML NameID).</summary>
    public string Subject { get; private init; }

    public DateTime LinkedAtUtc { get; private init; }

#pragma warning disable CS8618 // Used by EF Core only.
    private ExternalLogin()
    {
    }
#pragma warning restore CS8618
}

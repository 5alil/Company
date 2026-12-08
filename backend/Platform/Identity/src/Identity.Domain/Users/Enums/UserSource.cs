namespace Identity.Domain.Users.Enums;

/// <summary>Where the user came from: created by an administrator with a password, or by the first SSO sign-in.</summary>
public enum UserSource
{
    Local = 1,
    External = 2,
}

namespace Identity.Domain.Users.Enums;

/// <summary>Whether a user may sign in. A disabled user keeps their data but cannot sign in or refresh a session.</summary>
public enum UserStatus
{
    Active = 1,
    Disabled = 2,
}

namespace Identity.Application.Features.Account.SignIn;

/// <summary>Command: sign in with a local user name and password.</summary>
public sealed record SignInCommand(string? UserName, string? Password);

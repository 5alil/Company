using Identity.Domain.Users.Policies;

namespace Identity.Domain.Tests.Users;

public class PasswordPolicyTests
{
    private readonly PasswordPolicy _policy = new();

    [Fact]
    public void Accepts_a_password_that_follows_every_rule() =>
        Assert.True(_policy.Validate("Strong-Pass1", "Password").IsSuccess);

    [Fact]
    public void Reports_every_broken_rule_on_the_given_field()
    {
        var result = _policy.Validate("short", "NewPassword");

        Assert.True(result.IsFailure);
        Assert.Equal(
            ["User.Password.TooShort", "User.Password.Uppercase", "User.Password.Digit"],
            result.Errors.Select(e => e.Code));
        Assert.All(result.Errors, e => Assert.Equal("NewPassword", e.Field));
    }

    [Fact]
    public void Treats_null_as_empty() =>
        Assert.Contains(_policy.Validate(null, "Password").Errors, e => e.Code == "User.Password.TooShort");

    [Fact]
    public void Rejects_a_password_longer_than_the_maximum() =>
        Assert.Contains(_policy.Validate("Aa1" + new string('x', 200), "Password").Errors, e => e.Code == "User.Password.TooLong");

    [Fact]
    public void Requires_a_symbol_only_when_configured()
    {
        Assert.True(_policy.Validate("Strong1Pass", "Password").IsSuccess);
        Assert.Contains(
            (_policy with { RequireNonAlphanumeric = true }).Validate("Strong1Pass", "Password").Errors,
            e => e.Code == "User.Password.Symbol");
    }
}

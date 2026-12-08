namespace Identity.Domain.Users;

/// <summary>Identity of the User aggregate: the internal user id that every service uses (JWT <c>sub</c>).</summary>
public readonly record struct UserId(Guid Value)
{
    public static UserId New() => new(Guid.NewGuid());

    public override string ToString() => Value.ToString();
}

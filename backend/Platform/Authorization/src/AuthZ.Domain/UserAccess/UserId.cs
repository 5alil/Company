namespace AuthZ.Domain.UserAccess;

/// <summary>Identity of a UserAccess: the internal user id issued by the Identity service (JWT <c>sub</c>).</summary>
public readonly record struct UserId(Guid Value)
{
    public override string ToString() => Value.ToString();
}

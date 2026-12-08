namespace AuthZ.Domain.Roles;

/// <summary>Identity of the Role aggregate.</summary>
public readonly record struct RoleId(Guid Value)
{
    public static RoleId New() => new(Guid.NewGuid());

    public override string ToString() => Value.ToString();
}

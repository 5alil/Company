namespace Sales.Domain.Customers;

/// <summary>Identity of the Customer aggregate.</summary>
public readonly record struct CustomerId(Guid Value)
{
    public static CustomerId New() => new(Guid.NewGuid());

    public override string ToString() => Value.ToString();
}

using AuthZ.Domain.PermissionCatalog.ValueObjects;

namespace AuthZ.Domain.Tests.PermissionCatalog;

public class PermissionCodeTests
{
    [Theory]
    [InlineData("Sales.Customers.View")]
    [InlineData("Inventory.Warehouses.Manage")]
    [InlineData("Payments.Invoices2.Refund")]
    public void Accepts_module_resource_action(string value)
    {
        var code = PermissionCode.Create(value);

        Assert.True(code.IsSuccess);
        Assert.Equal(value, code.Value.Value);
    }

    [Fact]
    public void Module_is_the_first_segment() =>
        Assert.Equal("Sales", PermissionCode.Create("Sales.Customers.View").Value.Module);

    [Fact]
    public void Surrounding_spaces_are_trimmed() =>
        Assert.Equal("Sales.Customers.View", PermissionCode.Create("  Sales.Customers.View ").Value.Value);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Sales.Customers")]
    [InlineData("Sales.Customers.View.All")]
    [InlineData("sales.customers.view")]
    [InlineData("Sales.Customers.*")]
    [InlineData("Sales..View")]
    [InlineData("Sales.Customer s.View")]
    public void Refuses_anything_else(string? value) =>
        Assert.True(PermissionCode.Create(value).IsFailure);

    [Fact]
    public void Refuses_codes_longer_than_the_maximum() =>
        Assert.True(PermissionCode.Create("Sales.Customers." + new string('V', PermissionCode.MaxLength)).IsFailure);
}

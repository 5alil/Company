namespace Sales.Application.Features.Customers.Commands.UpdateCustomer;

/// <summary>Command: change a customer's name, email, phone and default warehouse.</summary>
public sealed record UpdateCustomerCommand(Guid Id, string? Name, string? Email, string? Phone, Guid? DefaultWarehouseId = null);

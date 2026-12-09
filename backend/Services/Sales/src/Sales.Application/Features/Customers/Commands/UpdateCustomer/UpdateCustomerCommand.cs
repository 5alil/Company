namespace Sales.Application.Features.Customers.Commands.UpdateCustomer;

/// <summary>Command: change a customer's name, email, phone and default warehouse.</summary>
/// <param name="Version">The version the client read (round-2 B-01); a stale one answers 409.</param>
public sealed record UpdateCustomerCommand(Guid Id, string? Name, string? Email, string? Phone, Guid? DefaultWarehouseId = null, long? Version = null);

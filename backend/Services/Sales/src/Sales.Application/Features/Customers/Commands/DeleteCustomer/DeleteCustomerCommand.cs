namespace Sales.Application.Features.Customers.Commands.DeleteCustomer;

/// <summary>Command: remove a customer.</summary>
public sealed record DeleteCustomerCommand(Guid Id);

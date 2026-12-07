namespace Sales.Application.Features.Customers.Commands.CreateCustomer;

/// <summary>Command: register a new customer.</summary>
public sealed record CreateCustomerCommand(string? Name, string? Email, string? Phone);

using Microsoft.Extensions.DependencyInjection;
using Sales.Application.Features.Customers.Commands.CreateCustomer;
using Sales.Application.Features.Customers.Commands.DeleteCustomer;
using Sales.Application.Features.Customers.Commands.UpdateCustomer;
using Sales.Application.Features.Customers.Queries.GetCustomerById;
using Sales.Application.Features.Customers.Queries.ListCustomers;

namespace Sales.Application;

/// <summary>Registers the Sales use-case handlers.</summary>
public static class DependencyInjection
{
    public static IServiceCollection AddSalesApplication(this IServiceCollection services)
    {
        services.AddScoped<ListCustomersQueryHandler>();
        services.AddScoped<GetCustomerByIdQueryHandler>();
        services.AddScoped<CreateCustomerCommandHandler>();
        services.AddScoped<UpdateCustomerCommandHandler>();
        services.AddScoped<DeleteCustomerCommandHandler>();
        return services;
    }
}

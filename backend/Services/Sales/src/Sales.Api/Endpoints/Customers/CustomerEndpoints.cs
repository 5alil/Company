using System.ComponentModel;
using BB.Web;
using Microsoft.AspNetCore.Http.HttpResults;
using Platform.Authorization.Client.Enforcement;
using Sales.Api.Permissions;
using Sales.Api.Requests;
using Sales.Application.Features.Customers;
using Sales.Application.Features.Customers.Commands.CreateCustomer;
using Sales.Application.Features.Customers.Commands.DeleteCustomer;
using Sales.Application.Features.Customers.Commands.UpdateCustomer;
using Sales.Application.Features.Customers.Queries.GetCustomerById;
using Sales.Application.Features.Customers.Queries.ListCustomers;

namespace Sales.Api.Endpoints.Customers;

/// <summary>HTTP surface of the Customers feature. Thin: binds input, calls the use-case handler, maps the result.</summary>
public static class CustomerEndpoints
{
    // Reads need Sales.Customers.View (or Manage: who may change may also read), changes Sales.Customers.Manage (docs/AUTH-PLAN.md §7).
    public static IEndpointRouteBuilder MapCustomerEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/customers").WithTags("Customers");

        group.MapGet("/", ListCustomers)
            .WithName("ListCustomers")
            .WithSummary("List customers")
            .WithDescription("One page of customers ordered by name. `search` matches name or email (case-insensitive) or phone.")
            .RequirePermission(SalesPermissions.CustomersView, SalesPermissions.CustomersManage);

        group.MapGet("/{id:guid}", GetCustomerById)
            .WithName("GetCustomerById")
            .WithSummary("Get a customer")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequirePermission(SalesPermissions.CustomersView, SalesPermissions.CustomersManage);

        group.MapPost("/", CreateCustomer)
            .WithName("CreateCustomer")
            .WithSummary("Create a customer")
            .WithDescription("Name, email and phone are required. The email is stored lower-case and must be unique. "
                + "`defaultWarehouseId` is optional and must be an active warehouse from GET /warehouses. "
                + "400: invalid fields (`errors` is keyed by field). 409: the email is already used.")
            .ProducesValidationProblem(StatusCodes.Status400BadRequest)
            .ProducesValidationProblem(StatusCodes.Status409Conflict)
            .RequirePermission(SalesPermissions.CustomersManage);

        group.MapPut("/{id:guid}", UpdateCustomer)
            .WithName("UpdateCustomer")
            .WithSummary("Update a customer")
            .WithDescription("Replaces name, email and phone. Same rules as create.")
            .ProducesValidationProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesValidationProblem(StatusCodes.Status409Conflict)
            .RequirePermission(SalesPermissions.CustomersManage);

        group.MapDelete("/{id:guid}", DeleteCustomer)
            .WithName("DeleteCustomer")
            .WithSummary("Delete a customer")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequirePermission(SalesPermissions.CustomersManage);

        return app;
    }

    private static async Task<Ok<PagedResult<CustomerDto>>> ListCustomers(
        [Description("Text to look for in name, email or phone.")] string? search,
        [Description("1-based page number. Default 1.")] int? page,
        [Description("Rows per page, 1-100. Default 10.")] int? pageSize,
        ListCustomersQueryHandler handler,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await handler.Handle(new ListCustomersQuery(search, page ?? 1, pageSize ?? 10), cancellationToken));

    private static async Task<Results<Ok<CustomerDto>, ProblemHttpResult>> GetCustomerById(
        [Description("Customer id.")] Guid id, GetCustomerByIdQueryHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.Handle(new GetCustomerByIdQuery(id), cancellationToken);
        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.ToProblem();
    }

    private static async Task<Results<Created<CustomerDto>, ProblemHttpResult>> CreateCustomer(
        CustomerRequest request, CreateCustomerCommandHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.Handle(new CreateCustomerCommand(request.Name, request.Email, request.Phone, request.DefaultWarehouseId), cancellationToken);
        return result.IsSuccess ? TypedResults.Created($"/customers/{result.Value.Id}", result.Value) : result.ToProblem();
    }

    private static async Task<Results<Ok<CustomerDto>, ProblemHttpResult>> UpdateCustomer(
        [Description("Customer id.")] Guid id, CustomerRequest request, UpdateCustomerCommandHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.Handle(new UpdateCustomerCommand(id, request.Name, request.Email, request.Phone, request.DefaultWarehouseId, request.Version), cancellationToken);
        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.ToProblem();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> DeleteCustomer(
        [Description("Customer id.")] Guid id, DeleteCustomerCommandHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.Handle(new DeleteCustomerCommand(id), cancellationToken);
        return result.IsSuccess ? TypedResults.NoContent() : result.ToProblem();
    }
}

using Microsoft.AspNetCore.Http.HttpResults;
using Sales.Application.Features.Warehouses;
using Sales.Application.Features.Warehouses.Queries.ListWarehouses;

namespace Sales.Api.Endpoints.Warehouses;

/// <summary>Read-only HTTP surface of Sales' warehouse copies (Inventory owns warehouses; Kafka keeps this copy current).</summary>
public static class WarehouseEndpoints
{
    // TODO: require SalesPermissions.CustomersView once authentication is wired (Platform.Authorization.Client).
    public static IEndpointRouteBuilder MapWarehouseEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/warehouses").WithTags("Warehouses");

        group.MapGet("/", ListWarehouses)
            .WithName("ListSalesWarehouses")
            .WithSummary("List warehouses (copy from Inventory)")
            .WithDescription("Active warehouses ordered by code, as received from Inventory on Kafka topic `inventory.warehouses.v1`. "
                + "Used to pick a customer's default warehouse. Changes made in Inventory show up here after the event is consumed (about a second).");

        return app;
    }

    private static async Task<Ok<IReadOnlyList<WarehouseDto>>> ListWarehouses(ListWarehousesQueryHandler handler, CancellationToken cancellationToken) =>
        TypedResults.Ok(await handler.Handle(new ListWarehousesQuery(), cancellationToken));
}

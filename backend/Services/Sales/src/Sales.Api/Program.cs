using System.Text.Json.Serialization;
using BB.Web;
using Sales.Api.Endpoints.Customers;
using Sales.Api.Endpoints.Warehouses;
using Sales.Application;
using Sales.Infrastructure;
using Sales.Infrastructure.Persistence;

const string ApiTitle = "Sales";

var builder = WebApplication.CreateBuilder(args);

// Strict numbers: the OpenAPI document then types ints as `integer` (not `integer | string`) for the generated TS client.
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict);
builder.Services.AddProblemDetails();
builder.Services.AddServiceApiDocs(ApiTitle, "Sales service: customers, and a read-only copy of Inventory's warehouses fed by Kafka. Errors are RFC 7807 problem details.");
builder.Services.AddSalesApplication();
builder.Services.AddSalesInfrastructure(builder.Configuration);

var app = builder.Build();

app.UseGatewayForwardedHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    // Dev convenience: bring the SALES schema up to date on start. Other environments run migrations in the pipeline.
    await app.Services.MigrateSalesDatabaseAsync();
}

app.MapServiceApiDocs(ApiTitle);
app.MapGet("/health", () => TypedResults.Ok(new { status = "ok", service = "sales" })).ExcludeFromDescription();
app.MapCustomerEndpoints();
app.MapWarehouseEndpoints();

app.Run();

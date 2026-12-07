using System.Text.Json.Serialization;
using BB.Web;
using Inventory.Api.Endpoints.Warehouses;
using Inventory.Application;
using Inventory.Infrastructure;
using Inventory.Infrastructure.Persistence;

const string ApiTitle = "Inventory";

var builder = WebApplication.CreateBuilder(args);

// Strict numbers: the OpenAPI document then types ints as `integer` (not `integer | string`) for the generated TS client.
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict);
builder.Services.AddProblemDetails();
builder.Services.AddServiceApiDocs(ApiTitle, "Inventory service: warehouses. Errors are RFC 7807 problem details.");
builder.Services.AddInventoryApplication();
builder.Services.AddInventoryInfrastructure(builder.Configuration);

var app = builder.Build();

app.UseGatewayForwardedHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    // Dev convenience: bring the INVENTORY schema up to date on start. Other environments run migrations in the pipeline.
    await app.Services.MigrateInventoryDatabaseAsync();
}

app.MapServiceApiDocs(ApiTitle);
app.MapGet("/health", () => TypedResults.Ok(new { status = "ok", service = "inventory" })).ExcludeFromDescription();
app.MapWarehouseEndpoints();

app.Run();

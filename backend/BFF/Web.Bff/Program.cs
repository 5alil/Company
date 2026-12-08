var builder = WebApplication.CreateBuilder(args);

// API gateway for the React app: every service is exposed under /api/<service>/... and forwarded with YARP.
// Routes and service addresses live in the "ReverseProxy" section of appsettings.
builder.Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    // One Swagger page for every service behind the gateway (/swagger), with a dropdown per service.
    // Each document comes from the service itself through its route; "Try it out" calls go through the gateway too.
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/api/sales/openapi/v1.json", "Sales");
        options.SwaggerEndpoint("/api/inventory/openapi/v1.json", "Inventory");
        options.SwaggerEndpoint("/api/identity/openapi/v1.json", "Identity");
        options.RoutePrefix = "swagger";
        options.DocumentTitle = "Company APIs";
        options.DisplayRequestDuration();
    });
}

app.MapGet("/health", () => TypedResults.Ok(new { status = "ok", service = "web-bff" }));
app.MapReverseProxy();

app.Run();

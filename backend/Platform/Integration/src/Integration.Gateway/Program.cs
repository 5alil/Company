using BB.Infrastructure.Health;
using BB.Observability;
using Integration.Application;
using Integration.Connectors.Abstractions.Registration;
using Integration.Connectors.MockPartner;
using Integration.Infrastructure;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

// Integration.Gateway: the only public Integration host (docs/INTEGRATION-PLAN.md D12): partner webhooks (I5) and queries (I6) with API key + HMAC. Phase I2: the host, its health and readiness, the connector registry and the start-up checks.
var builder = WebApplication.CreateBuilder(args);
builder.AddPlatformObservability("integration-gateway");

builder.Services.AddConnector<MockPartnerConnector>();
builder.Services.AddIntegrationApplication(enforceAllowedHosts: !builder.Environment.IsDevelopment());
builder.Services.AddIntegrationInfrastructure(builder.Configuration);

var app = builder.Build();
app.UsePlatformObservability();

// Liveness and readiness only (Oracle reachable); no other endpoint yet. Migrations belong to Integration.Api.
app.MapGet("/health", () => TypedResults.Ok(new { status = "ok", service = "integration-gateway" }));
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains(PlatformHealth.ReadinessTag) });

app.Run();

using BB.Infrastructure.Health;
using BB.Observability;
using Integration.Application;
using Integration.Connectors.Abstractions.Registration;
using Integration.Connectors.MockPartner;
using Integration.Infrastructure;
using Integration.Infrastructure.Async;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

// Integration.Worker (docs/INTEGRATION-PLAN.md D21): the consumer of integration.requests.v1 and the retry pump (phase I4),
// the inbound pump (I5: stored partner webhooks → integration.inbound.<capability>.v1); it also publishes the Integration outbox (async results). Health, readiness, the connector
// registry and the start-up checks as in I2.
var builder = WebApplication.CreateBuilder(args);
builder.AddPlatformObservability("integration-worker");

builder.Services.AddConnector<MockPartnerConnector>();
builder.Services.AddIntegrationApplication(enforceAllowedHosts: !builder.Environment.IsDevelopment());
builder.Services.AddIntegrationInfrastructure(builder.Configuration);
builder.Services.AddIntegrationAsyncWorker(builder.Configuration);

var app = builder.Build();
app.UsePlatformObservability();

// Liveness and readiness only (Oracle reachable); no other endpoint yet. Migrations belong to Integration.Api.
app.MapGet("/health", () => TypedResults.Ok(new { status = "ok", service = "integration-worker" }));
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains(PlatformHealth.ReadinessTag) });

app.Run();

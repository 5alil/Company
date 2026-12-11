using System.Text.Json.Serialization;
using BB.Observability;
using BB.Security;
using BB.Web;
using Platform.Authorization.Client;
using Platform.Authorization.Client.Enforcement;
using Platform.Notification.Client;
using Workflow.Api.Permissions;
using Workflow.Application;
using Workflow.Infrastructure;
using Workflow.Infrastructure.Persistence;

const string ApiTitle = "Workflow";

var builder = WebApplication.CreateBuilder(args);
// Technical logs (ILogger -> ECS -> Elasticsearch / stdout), problem details and the request line: docs/LOGGING-PLAN.md.
builder.AddPlatformObservability("workflow");

// Strict numbers: the OpenAPI document then types ints as `integer` (not `integer | string`) for the generated TS client.
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict);
builder.Services.AddServiceApiDocs(ApiTitle, "Workflow service: definitions, cases, tasks and jobs. Errors are RFC 7807 problem details.");
builder.Services.AddWorkflowApplication();
builder.Services.AddWorkflowInfrastructure(builder.Configuration);
// Every endpoint needs a valid access token from the Identity service (BB.Security); health and OpenAPI opt out.
builder.Services.AddPlatformAuthentication(builder.Configuration);
// Every endpoint also needs a permission: declared here (manifest to Authorization), checked from the Kafka snapshot cache.
builder.Services.AddPlatformAuthorization(builder.Configuration, WorkflowPermissions.Declare);
// Thin "changed" messages through the outbox to Notification; topics and their permissions published at startup.
builder.Services.AddPlatformRealtime(builder.Configuration, WorkflowRealtimeTopics.Service, WorkflowRealtimeTopics.Declare);

var app = builder.Build();

// `dotnet Workflow.Api.dll --migrate` brings the WORKFLOW schema up to date and exits. The Helm chart runs it once per
// release, as a pre-install/pre-upgrade Job, before any new pod starts; pods only migrate in Development.
if (args.Contains("--migrate", StringComparer.Ordinal))
{
    await app.Services.MigrateWorkflowDatabaseAsync();
    return;
}

app.UsePlatformObservability();
app.UseGatewayForwardedHeaders();

if (app.Environment.IsDevelopment())
{
    // Dev convenience: bring the WORKFLOW schema up to date on start. Other environments run migrations in the pipeline.
    await app.Services.MigrateWorkflowDatabaseAsync();
}

app.MapServiceApiDocs(ApiTitle);
app.UsePlatformAuthentication();
app.MapGet("/health", () => TypedResults.Ok(new { status = "ok", service = "workflow" })).ExcludeFromDescription().AllowAnonymous();
app.MapPlatformReadiness();
app.VerifyEveryEndpointRequiresAPermission();

app.Run();

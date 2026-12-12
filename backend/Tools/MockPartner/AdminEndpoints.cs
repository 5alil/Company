namespace MockPartner;

/// <summary>
/// Test controls (no API key: Development and CI only). <c>/admin/send-webhook</c> (docs/INTEGRATION-PLAN.md §16) sends a
/// signed webhook to Integration.Gateway; <c>/admin/query-customer</c> comes with phase I6.
/// </summary>
internal static class AdminEndpoints
{
    public static void MapAdminEndpoints(this WebApplication app)
    {
        var admin = app.MapGroup("/admin");
        admin.MapGet("/mode", (MockPartnerState state) => Results.Ok(new ModeBody(state.Mode)));
        admin.MapPut("/mode", (ModeBody body, MockPartnerState state) =>
        {
            state.Mode = body.Mode;
            return Results.Ok(new ModeBody(state.Mode));
        });
        admin.MapGet("/stats", (MockPartnerState state) => Results.Ok(new { mode = state.Mode, requests = state.Counters, crmCustomers = state.Customers.Count }));
        admin.MapGet("/crm/{externalRef}", (string externalRef, MockPartnerState state) =>
            state.Customers.TryGetValue(externalRef, out var record) ? Results.Ok(record) : Results.NotFound());
        admin.MapGet("/crm-keys", (MockPartnerState state) => Results.Ok(state.CrmKeys));
        admin.MapPost("/send-webhook", async (SendWebhookBody? body, WebhookSender sender, CancellationToken cancellationToken) =>
            Results.Ok(await sender.SendAsync(body ?? new SendWebhookBody(), cancellationToken)));
        admin.MapPost("/reset", (MockPartnerState state) =>
        {
            state.Reset();
            return Results.NoContent();
        });
    }
}

internal sealed record ModeBody(PartnerMode Mode);

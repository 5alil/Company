using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BB.Observability.Tests.Support;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Serilog.Events;
using Web.Bff.Tests.Support;

namespace Web.Bff.Tests;

/// <summary>
/// docs/BACKGROUND-JOBS-PLAN.md §9 (phase J6): Web.Bff's own <c>ReverseProxy</c> routes for the Sales job worker, from
/// its appsettings(.Development).json, forward <c>/api/jobs/sales/...</c> to the <c>sales-worker</c> cluster as
/// <c>/jobs/sales/...</c> with the user's token and <c>X-Forwarded-Prefix: /api</c>, so the worker's links come back
/// under <c>/api</c>. Only the cluster address is replaced by a <see cref="FakeWorker"/>.
/// </summary>
public sealed class JobsRoutesTests : IAsyncLifetime
{
    private const string Token = "Bearer user-token";

    private readonly CapturingSink _sink = new();
    private FakeWorker _worker = null!;
    private WebApplication _gateway = null!;

    public async Task InitializeAsync()
    {
        _worker = await FakeWorker.StartAsync();
        _gateway = await StartAsync(_worker.Address);
    }

    public async Task DisposeAsync()
    {
        await _gateway.DisposeAsync();
        await _worker.DisposeAsync();
    }

    [Fact]
    public async Task Api_jobs_sales_reaches_the_worker_as_jobs_sales_with_the_token_and_the_api_prefix()
    {
        using var response = await Send(HttpMethod.Get, "/api/jobs/sales/summary", Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("sales-worker", response.Headers.GetValues("X-Upstream-Service").Single());
        Assert.Equal("Web.Bff", response.Headers.GetValues("X-Gateway").Single());
        var seen = Assert.Single(_worker.Seen);
        Assert.Equal("/jobs/sales/summary", seen.Path);
        Assert.Equal("/api", seen.ForwardedPrefix);
        Assert.Equal("/api", seen.PathBase);
        Assert.Equal(Token, seen.Authorization);
    }

    [Fact]
    public async Task Query_strings_pass_through_unchanged()
    {
        using var response = await Send(HttpMethod.Get, "/api/jobs/sales/runs?state=Failed&state=Cancelled&page=2", Token);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("/jobs/sales/runs", body.GetProperty("path").GetString());
        Assert.Equal("?state=Failed&state=Cancelled&page=2", body.GetProperty("query").GetString());
    }

    [Fact]
    public async Task Run_now_keeps_the_idempotency_key_and_its_status_url_comes_back_under_api()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/jobs/sales/definitions/sales.messaging.purge/runs")
        {
            Content = JsonContent.Create(new { input = new { olderThanDays = 7 } }),
        };
        request.Headers.Add("Authorization", Token);
        request.Headers.Add("Idempotency-Key", "key-1");

        using var response = await _gateway.GetTestClient().SendAsync(request);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal("/api/jobs/sales/runs/61", response.Headers.Location?.OriginalString);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("/api/jobs/sales/runs/61", body.GetProperty("statusUrl").GetString());
        var seen = Assert.Single(_worker.Seen);
        Assert.Equal("POST", seen.Method);
        Assert.Equal("/jobs/sales/definitions/sales.messaging.purge/runs", seen.Path);
        Assert.Equal("key-1", seen.IdempotencyKey);
    }

    [Fact]
    public async Task Without_a_token_the_gateway_answers_401_and_the_worker_is_not_called()
    {
        using var response = await Send(HttpMethod.Get, "/api/jobs/sales/summary", authorization: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(_worker.Seen);
    }

    [Fact]
    public async Task The_openapi_document_is_public_and_its_server_url_is_the_gateways_api_base()
    {
        using var response = await Send(HttpMethod.Get, "/api/jobs/sales/openapi/v1.json", authorization: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var seen = Assert.Single(_worker.Seen);
        Assert.Equal("/openapi/v1.json", seen.Path);
        Assert.Equal("/api", seen.PathBase);
        // Paths are /jobs/{service}/...: with the server URL .../api, "Try it out" and orval call /api/jobs/sales/....
        var document = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Sales jobs", document.GetProperty("info").GetProperty("title").GetString());
        Assert.Equal("http://localhost/api", document.GetProperty("servers")[0].GetProperty("url").GetString());
    }

    [Fact]
    public async Task The_swagger_ui_is_public_and_reaches_the_workers_swagger()
    {
        using var response = await Send(HttpMethod.Get, "/api/jobs/sales/swagger/index.html", authorization: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("/swagger/index.html", Assert.Single(_worker.Seen).Path);
    }

    [Fact]
    public async Task The_overview_is_not_taken_by_the_proxy_and_uses_the_same_cluster()
    {
        using var response = await Send(HttpMethod.Get, "/api/jobs/overview", Token, "Sales.Jobs.View");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var item = Assert.Single((await response.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray());
        Assert.Equal("sales", item.GetProperty("service").GetString());
        Assert.Equal("Sales", item.GetProperty("name").GetString());
        Assert.Equal("المبيعات", item.GetProperty("nameAr").GetString());
        Assert.Equal("ok", item.GetProperty("status").GetString());
        Assert.Equal("/jobs/sales/summary", Assert.Single(_worker.Seen).Path);
    }

    [Fact]
    public async Task A_stopped_worker_is_a_502_problem_with_an_error_id_from_the_gateway()
    {
        await using var gateway = await StartAsync(FakeWorker.ClosedAddress());
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/jobs/sales/summary");
        request.Headers.Add("Authorization", Token);

        using var response = await gateway.GetTestClient().SendAsync(request);

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(problem.TryGetProperty("errorId", out _));
        var error = Assert.Single(_sink.Events, e => e.Level >= LogEventLevel.Error);
        Assert.Equal("sales-worker", CapturingSink.Scalar(error, "Cluster"));
    }

    [Fact]
    public void The_sales_worker_cluster_is_the_container_in_production_and_port_5088_in_development()
    {
        static JsonElement Read(string file) =>
            JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, file))).RootElement;
        static string Address(JsonElement settings) => settings.GetProperty("ReverseProxy").GetProperty("Clusters")
            .GetProperty("sales-worker").GetProperty("Destinations").GetProperty("primary").GetProperty("Address").GetString()!;

        var production = Read("appsettings.json");
        Assert.Equal("http://sales-worker:8080/", Address(production));
        Assert.Equal("http://localhost:5088/", Address(Read("appsettings.Development.json")));

        var worker = Assert.Single(production.GetProperty("Jobs").GetProperty("Workers").EnumerateArray());
        Assert.Equal("sales", worker.GetProperty("Service").GetString());
        Assert.Equal("sales-worker", worker.GetProperty("Cluster").GetString());
        Assert.Equal("Sales.Jobs.View", worker.GetProperty("ViewPermission").GetString());
        Assert.Equal("Sales.Jobs.Manage", worker.GetProperty("ManagePermission").GetString());
    }

    private Task<WebApplication> StartAsync(string workerAddress) =>
        JobsGateway.StartAsync(_sink, new Dictionary<string, string?>
        {
            ["ReverseProxy:Clusters:sales-worker:Destinations:primary:Address"] = workerAddress,
        }, useBffSettings: true);

    private Task<HttpResponseMessage> Send(HttpMethod method, string path, string? authorization, string? permissions = null)
    {
        var request = new HttpRequestMessage(method, path);
        if (authorization is not null)
        {
            request.Headers.Add("Authorization", authorization);
        }

        if (permissions is not null)
        {
            request.Headers.Add(TestUser.PermissionsHeader, permissions);
        }

        return _gateway.GetTestClient().SendAsync(request);
    }
}

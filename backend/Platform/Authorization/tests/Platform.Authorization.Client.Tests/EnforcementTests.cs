using System.Security.Claims;
using AuthZ.Contracts.Events;
using BB.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Platform.Authorization.Client.Cache;
using Platform.Authorization.Client.Enforcement;

namespace Platform.Authorization.Client.Tests;

public class EnforcementTests
{
    private const string View = "Sales.Customers.View";
    private const string Manage = "Sales.Customers.Manage";

    private readonly PermissionCache _cache = new();
    private readonly IAuthorizationService _authorization;

    public EnforcementTests()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAuthorizationCore();
        services.AddSingleton(_cache);
        services.AddSingleton<IPermissionChecker, PermissionChecker>();
        services.AddSingleton<IAuthorizationHandler, PermissionAuthorizationHandler>();
        _authorization = services.BuildServiceProvider().GetRequiredService<IAuthorizationService>();
    }

    private static ClaimsPrincipal SignedIn(Guid userId) =>
        new(new ClaimsIdentity([new Claim(TokenClaimTypes.Subject, userId.ToString())], authenticationType: "Bearer"));

    private Guid UserWith(params string[] permissions)
    {
        var id = Guid.NewGuid();
        _cache.Apply(new EffectivePermissionsSnapshot(id, permissions, 1, DateTime.UtcNow));
        return id;
    }

    private async Task<bool> AllowedAsync(ClaimsPrincipal user, params string[] anyOf) =>
        (await _authorization.AuthorizeAsync(user, null, [new PermissionRequirement(anyOf)])).Succeeded;

    [Fact]
    public async Task A_user_with_the_permission_is_allowed()
    {
        _cache.MarkReady();

        Assert.True(await AllowedAsync(SignedIn(UserWith(View)), View));
    }

    [Fact]
    public async Task A_user_without_it_is_denied()
    {
        _cache.MarkReady();

        Assert.False(await AllowedAsync(SignedIn(UserWith(View)), Manage));
    }

    [Fact]
    public async Task One_of_several_permissions_is_enough()
    {
        _cache.MarkReady();

        Assert.True(await AllowedAsync(SignedIn(UserWith(Manage)), View, Manage));
    }

    [Fact]
    public async Task Fails_closed_for_an_unknown_user()
    {
        _cache.MarkReady();

        Assert.False(await AllowedAsync(SignedIn(Guid.NewGuid()), View));
    }

    [Fact]
    public async Task Fails_closed_while_the_cache_is_loading()
    {
        var id = UserWith(View);

        Assert.False(await AllowedAsync(SignedIn(id), View));
    }

    [Fact]
    public async Task Fails_closed_without_a_signed_in_user()
    {
        _cache.MarkReady();
        UserWith(View);

        Assert.False(await AllowedAsync(new ClaimsPrincipal(new ClaimsIdentity()), View));
    }

    [Fact]
    public void A_requirement_needs_at_least_one_permission() =>
        Assert.ThrowsAny<ArgumentException>(() => new PermissionRequirement([]));

    [Fact]
    public void The_attribute_carries_one_requirement_with_its_permissions()
    {
        var requirement = Assert.IsType<PermissionRequirement>(Assert.Single(new HasPermissionAttribute(View, Manage).GetRequirements()));

        Assert.Equal([View, Manage], requirement.Permissions);
    }

    [Fact]
    public void Endpoints_expose_the_permissions_they_require()
    {
        var app = WebApplication.CreateBuilder().Build();
        app.MapGet("/customers", () => "ok").RequirePermission(View, Manage);

        var endpoint = Assert.Single(((IEndpointRouteBuilder)app).DataSources.SelectMany(s => s.Endpoints));

        Assert.Equal([View, Manage], endpoint.GetRequiredPermissions());
        Assert.NotNull(endpoint.Metadata.GetMetadata<IAuthorizeData>());
    }

    [Fact]
    public void Startup_fails_when_an_endpoint_has_no_permission()
    {
        var app = WebApplication.CreateBuilder().Build();
        app.MapGet("/health", () => "ok").AllowAnonymous();
        app.MapGet("/customers", () => "ok").RequirePermission(View);
        app.MapPost("/customers", () => "ok").RequireAuthorization();

        var error = Assert.Throws<InvalidOperationException>(() => app.VerifyEveryEndpointRequiresAPermission());

        Assert.Contains("POST /customers", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("/health", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Startup_passes_when_every_endpoint_is_covered()
    {
        var app = WebApplication.CreateBuilder().Build();
        app.MapGet("/health", () => "ok").AllowAnonymous();
        var group = app.MapGroup("/customers").RequirePermission(View);
        group.MapGet("/", () => "ok");

        app.VerifyEveryEndpointRequiresAPermission();
    }

    [Fact]
    public void Requirements_print_as_an_or_list() =>
        Assert.Equal("Permission: Sales.Customers.View or Sales.Customers.Manage", new PermissionRequirement([View, Manage]).ToString());
}

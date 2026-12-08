using BB.Security;
using Microsoft.AspNetCore.DataProtection;

namespace Web.Bff.Auth;

public static class BffAuthServiceCollectionExtensions
{
    /// <summary>
    /// Token validation for <c>/api/*</c> and <c>/bff/auth/me</c> (<c>BB.Security</c>, fail closed) plus the OIDC client
    /// side of <c>/bff/auth/*</c>.
    /// </summary>
    public static IServiceCollection AddBffAuth(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddPlatformAuthentication(configuration);

        var section = configuration.GetSection(BffAuthOptions.SectionName);
        var options = section.Get<BffAuthOptions>() ?? new BffAuthOptions();
        if (string.IsNullOrWhiteSpace(options.ClientSecret) || options.RedirectUris.Count == 0)
        {
            throw new InvalidOperationException($"{BffAuthOptions.SectionName}:ClientSecret and {BffAuthOptions.SectionName}:RedirectUris are required.");
        }

        services.Configure<BffAuthOptions>(section);

        // Keys that encrypt the auth cookies. Several instances must share them (a key ring in a shared store).
        services.AddDataProtection().SetApplicationName("Company.Web.Bff");

        var authority = configuration[$"{PlatformAuthenticationOptions.SectionName}:{nameof(PlatformAuthenticationOptions.Authority)}"]!;
        services.AddHttpClient<IdentityTokenClient>(client =>
        {
            client.BaseAddress = new Uri(authority.EndsWith('/') ? authority : authority + "/");
            client.Timeout = TimeSpan.FromSeconds(15);
        });

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<AuthCookies>();
        services.AddSingleton<RefreshCoordinator>();
        return services;
    }
}

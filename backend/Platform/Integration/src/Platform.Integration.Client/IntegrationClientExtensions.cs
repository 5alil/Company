using BB.Grpc.Client;
using Integration.Contracts.V1;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Platform.Integration.Client;

public static class IntegrationClientExtensions
{
    /// <summary>The BB.Grpc target name: settings in <c>Grpc:Clients:integration</c>.</summary>
    public const string Target = "integration";

    /// <summary>The audience of Integration's service tokens.</summary>
    public const string Audience = "integration";

    /// <summary>The scope of the capability services.</summary>
    public const string Scope = "integration.invoke";

    /// <summary>
    /// Integration's capabilities for this service (docs/INTEGRATION-PLAN.md §7): <see cref="IIntegrationClient"/> over
    /// the generated gRPC clients, registered through BB.Grpc's <c>AddPlatformGrpcClient</c>, so every call goes
    /// round-robin over every Integration.Api pod (<c>Grpc:Clients:integration:Address = dns:///...</c>) with this
    /// service's token (<c>ServiceClient</c> section; its machine client needs the <c>integration.invoke</c> scope and an
    /// entry in Integration's <c>Integration:Callers</c>).
    /// </summary>
    public static IServiceCollection AddPlatformIntegrationClient(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        services.AddPlatformGrpcClient<PartyVerification.PartyVerificationClient>(Target, Audience, Scope);
        services.AddOptions<IntegrationClientOptions>().Bind(configuration.GetSection(IntegrationClientOptions.SectionName));
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddTransient<SyncInvocation>();
        services.TryAddTransient<IPartyVerificationClient, PartyVerificationFacade>();
        services.TryAddTransient<IIntegrationClient, IntegrationClient>();
        return services;
    }
}

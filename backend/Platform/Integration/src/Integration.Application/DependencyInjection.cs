using Integration.Application.Abstractions;
using Integration.Application.Features.Bindings.Commands.SetBinding;
using Integration.Application.Features.Bindings.Queries.ListBindings;
using Integration.Application.Features.Connections.Commands.SetConnectionEnabled;
using Integration.Application.Features.Connections.Commands.SetConnectionPolicy;
using Integration.Application.Features.Connections.Commands.SetConnectionSecret;
using Integration.Application.Features.Connections.Commands.TestConnection;
using Integration.Application.Features.Connections.Commands.UpdateConnectionSettings;
using Integration.Application.Features.Connections.Queries.GetConnection;
using Integration.Application.Features.Connections.Queries.GetEffectiveConnection;
using Integration.Application.Features.Connections.Queries.ListConnections;
using Integration.Application.Features.Connectors.Queries.ListConnectors;
using Integration.Application.Features.Secrets.Commands.ReEncryptSecrets;
using Microsoft.Extensions.DependencyInjection;

namespace Integration.Application;

/// <summary>Registers the Integration use-case handlers.</summary>
public static class DependencyInjection
{
    /// <param name="enforceAllowedHosts">Settings URLs must use the connector's allowed hosts: true outside Development.</param>
    public static IServiceCollection AddIntegrationApplication(this IServiceCollection services, bool enforceAllowedHosts)
    {
        services.AddSingleton(new IntegrationApplicationOptions { EnforceAllowedHosts = enforceAllowedHosts });

        services.AddScoped<ListConnectorsQueryHandler>();
        services.AddScoped<ListConnectionsQueryHandler>();
        services.AddScoped<GetConnectionQueryHandler>();
        services.AddScoped<GetEffectiveConnectionQueryHandler>();
        services.AddScoped<UpdateConnectionSettingsCommandHandler>();
        services.AddScoped<SetConnectionPolicyCommandHandler>();
        services.AddScoped<SetConnectionSecretCommandHandler>();
        services.AddScoped<SetConnectionEnabledCommandHandler>();
        services.AddScoped<TestConnectionCommandHandler>();
        services.AddScoped<ListBindingsQueryHandler>();
        services.AddScoped<SetBindingCommandHandler>();
        services.AddScoped<ReEncryptSecretsCommandHandler>();
        return services;
    }
}

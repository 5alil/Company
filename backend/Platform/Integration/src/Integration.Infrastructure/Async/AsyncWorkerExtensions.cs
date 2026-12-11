using BB.Application.Security;
using BB.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Integration.Infrastructure.Async;

public static class AsyncWorkerExtensions
{
    /// <summary>
    /// Integration.Worker only (docs/INTEGRATION-PLAN.md D21, §8): the consumer of async requests and the retry pump.
    /// Call after <c>AddIntegrationInfrastructure</c>.
    /// </summary>
    public static IServiceCollection AddIntegrationAsyncWorker(this IServiceCollection services)
    {
        // The worker has no signed-in user: whatever it writes is by the system (audit actor "system").
        services.TryAddScoped<ICurrentUser, NoCurrentUser>();
        services.AddSingleton<AsyncRequestSignal>();
        services.AddScoped<AsyncInvoker>();
        services.AddScoped<AsyncRequestLeases>();
        services.AddScoped<AsyncRequestProcessor>();
        services.AddHostedService<AsyncRequestPump>();
        services.AddKafkaConsumer<AsyncRequestConsumer>();
        return services;
    }
}

/// <summary>The worker's <see cref="ICurrentUser"/>: nobody is signed in, so the audit actor is the system.</summary>
internal sealed class NoCurrentUser : ICurrentUser
{
    public bool IsAuthenticated => false;

    public Guid? UserId => null;

    public string? Name => null;

    public string? Email => null;

    public string? UserName => null;

    public string? SessionId => null;
}

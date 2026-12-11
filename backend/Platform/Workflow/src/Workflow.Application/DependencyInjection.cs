using Microsoft.Extensions.DependencyInjection;

namespace Workflow.Application;

/// <summary>Registers the Workflow use-case handlers. There is none yet: each feature adds its handlers here.</summary>
public static class DependencyInjection
{
    public static IServiceCollection AddWorkflowApplication(this IServiceCollection services)
    {
        return services;
    }
}

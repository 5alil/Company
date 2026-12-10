using BB.Application.Jobs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace BB.Infrastructure.Jobs;

public static class JobLockServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="IJobLock"/> on <typeparamref name="TDbContext"/>, whose model must apply
    /// <see cref="JobLockConfiguration"/> with the names of its single-holder jobs.
    /// </summary>
    public static IServiceCollection AddJobLock<TDbContext>(this IServiceCollection services)
        where TDbContext : DbContext
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IJobLock, EfJobLock<TDbContext>>();
        return services;
    }
}

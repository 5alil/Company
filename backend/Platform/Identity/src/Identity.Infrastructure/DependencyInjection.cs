using BB.Messaging;
using BB.Messaging.Outbox;
using Identity.Application.Abstractions;
using Identity.Application.Features.Users.Queries;
using Identity.Domain.Users;
using Identity.Infrastructure.Passwords;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.ReadModels;
using Identity.Infrastructure.Persistence.Repositories;
using Identity.Infrastructure.Sessions;
using Identity.Infrastructure.Time;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Identity.Infrastructure;

/// <summary>
/// Registers the Identity infrastructure: Oracle persistence, repositories, password hashing, the OpenIddict core
/// (stores on the same DbContext), sessions, clock and the Kafka outbox. The OpenIddict server itself is set up by the Api.
/// </summary>
public static class DependencyInjection
{
    public const string ConnectionStringName = "IdentityDb";

    public static IServiceCollection AddIdentityInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName)
            ?? throw new InvalidOperationException($"Connection string '{ConnectionStringName}' is not configured.");

        services.AddDbContext<IdentityDbContext>((sp, options) => options
            .UseOracle(connectionString, oracle =>
            {
                oracle.MigrationsHistoryTable("__EFMigrationsHistory", IdentityDbContext.Schema);
                oracle.UseOracleSQLCompatibility(OracleSQLCompatibility.DatabaseVersion23);
            })
            // A commit that adds outbox rows wakes the Kafka publisher immediately.
            .AddInterceptors(sp.GetRequiredService<OutboxSaveChangesInterceptor>()));

        services.AddOpenIddict()
            .AddCore(options => options.UseEntityFrameworkCore().UseDbContext<IdentityDbContext>());

        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IUserReadStore, UserReadStore>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<ISessionStore, OpenIddictSessionStore>();
        services.AddSingleton<IPasswordHasher, AspNetPasswordHasher>();
        services.AddSingleton<IClock, SystemClock>();

        // User and security events: written to OUTBOX_MESSAGES by the handlers, sent to Kafka by a background publisher.
        services.AddKafkaMessaging(configuration);
        services.AddKafkaOutbox<IdentityDbContext>();
        return services;
    }
}

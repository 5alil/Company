using Identity.Application.Features.Account;
using Identity.Application.Features.Account.ChangePassword;
using Identity.Application.Features.Account.SignIn;
using Identity.Application.Features.Users.Commands.CreateUser;
using Identity.Application.Features.Users.Commands.DisableUser;
using Identity.Application.Features.Users.Commands.EnableUser;
using Identity.Application.Features.Users.Commands.EnsureAdministrator;
using Identity.Application.Features.Users.Commands.ResetPassword;
using Identity.Application.Features.Users.Commands.RevokeUserSessions;
using Identity.Application.Features.Users.Commands.UnlockUser;
using Identity.Application.Features.Users.Commands.UpdateUser;
using Identity.Application.Features.Users.Queries.GetUserById;
using Identity.Application.Features.Users.Queries.ListUserSessions;
using Identity.Application.Features.Users.Queries.ListUsers;
using Identity.Domain.Users.Policies;
using Microsoft.Extensions.DependencyInjection;

namespace Identity.Application;

/// <summary>Registers the Identity use-case handlers and the sign-in policies.</summary>
public static class DependencyInjection
{
    public static IServiceCollection AddIdentityApplication(
        this IServiceCollection services, PasswordPolicy passwordPolicy, LockoutPolicy lockoutPolicy)
    {
        services.AddSingleton(passwordPolicy);
        services.AddSingleton(lockoutPolicy);

        services.AddScoped<CredentialVerifier>();
        services.AddScoped<SignInCommandHandler>();
        services.AddScoped<ChangePasswordCommandHandler>();

        services.AddScoped<ListUsersQueryHandler>();
        services.AddScoped<GetUserByIdQueryHandler>();
        services.AddScoped<ListUserSessionsQueryHandler>();
        services.AddScoped<CreateUserCommandHandler>();
        services.AddScoped<UpdateUserCommandHandler>();
        services.AddScoped<DisableUserCommandHandler>();
        services.AddScoped<EnableUserCommandHandler>();
        services.AddScoped<ResetPasswordCommandHandler>();
        services.AddScoped<UnlockUserCommandHandler>();
        services.AddScoped<RevokeUserSessionsCommandHandler>();
        services.AddScoped<EnsureAdministratorCommandHandler>();
        return services;
    }
}

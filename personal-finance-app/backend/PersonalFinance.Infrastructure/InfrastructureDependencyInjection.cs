using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PersonalFinance.Application.Abstractions.Identity;
using PersonalFinance.Application.Abstractions.Diagnostics;
using PersonalFinance.Application.Abstractions.Persistence;
using PersonalFinance.Application.Services;
using PersonalFinance.Infrastructure.Email;
using PersonalFinance.Infrastructure.Diagnostics;
using PersonalFinance.Infrastructure.Identity;
using PersonalFinance.Infrastructure.Persistence;

namespace PersonalFinance.Infrastructure;

public static class InfrastructureDependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                "The 'DefaultConnection' connection string is required.");

        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(connectionString));
        services.AddScoped<IApplicationDbContext>(provider =>
            provider.GetRequiredService<AppDbContext>());

        services.Configure<IdentityOptions>(options =>
        {
            options.User.RequireUniqueEmail = true;
            options.Lockout.AllowedForNewUsers = true;
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            options.Password.RequiredLength = 8;
            options.Password.RequireNonAlphanumeric = false;
        });

        services.AddIdentityCore<AppUser>()
            .AddSignInManager()
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddDefaultTokenProviders();

        services.AddScoped<IIdentityUserManager, IdentityUserManager>();
        services.AddScoped<IIdentityAuthenticator, IdentityAuthenticator>();
        services.Configure<BrevoOptions>(configuration.GetSection(BrevoOptions.SectionName));
        services.AddSingleton<ISmtpEmailClientFactory, SmtpEmailClientFactory>();
        services.AddScoped<IRecoveryEmailSender, BrevoRecoveryEmailSender>();
        services.AddScoped<IPasswordRecoveryLinkBuilder, PasswordRecoveryLinkBuilder>();
        services.AddScoped<IDevelopmentDiagnosticsService, DevelopmentDiagnosticsService>();
        services.AddScoped<IDatabaseHealthCheck, PostgresDatabaseHealthCheck>();

        return services;
    }
}

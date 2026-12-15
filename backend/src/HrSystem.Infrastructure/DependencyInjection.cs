using HrSystem.Application.Abstractions;
using HrSystem.Application.Users;
using HrSystem.Domain.Absences;
using HrSystem.Domain.Notifications;
using HrSystem.Domain.Projects;
using HrSystem.Domain.TimeTracking;
using HrSystem.Infrastructure.Identity;
using HrSystem.Infrastructure.Persistence;
using HrSystem.Infrastructure.Persistence.Seeding;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace HrSystem.Infrastructure;

public static class DependencyInjection
{
    /// <summary>The application's connection: a role that reads and changes data (hr_app).</summary>
    public const string ConnectionStringName = "Database";

    /// <summary>
    /// Optional connection for applying migrations: a role that may change the schema (hr_migrator).
    /// Without it, migrations go through <see cref="ConnectionStringName"/>.
    /// </summary>
    public const string MigrationsConnectionStringName = "Migrations";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);

        services.AddDbContext<AppDbContext>((serviceProvider, options) =>
        {
            var connectionString = serviceProvider.GetRequiredService<IConfiguration>()
                .GetConnectionString(ConnectionStringName);
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException($"Connection string '{ConnectionStringName}' is not configured.");
            }

            options.UseDatabase(connectionString);
        });
        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());

        services
            .AddIdentityCore<ApplicationUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 8;
                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddSignInManager<AppSignInManager>()
            .AddClaimsPrincipalFactory<AppUserClaimsPrincipalFactory>();
        services.AddScoped(sp => (AppSignInManager)sp.GetRequiredService<SignInManager<ApplicationUser>>());

        // How often a session cookie is checked against the database: a changed security stamp (e.g.
        // a password reset) or an ended employment signs the user out within this time.
        services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.FromMinutes(1));

        services.AddScoped<IUserAdministrationService, UserAdministrationService>();
        services.AddScoped<IUserDirectory, UserDirectory>();

        services.AddOptions<SeedOptions>().BindConfiguration(SeedOptions.SectionName);
        services.AddScoped<DemoDataSeeder>();
        services.AddScoped<DatabaseInitializer>();

        return services;
    }

    /// <summary>
    /// Configures <see cref="AppDbContext"/> for PostgreSQL. The application's and the migrations'
    /// connections differ only in the connection string.
    /// </summary>
    public static DbContextOptionsBuilder UseDatabase(this DbContextOptionsBuilder options, string connectionString) =>
        options
            .UseNpgsql(connectionString, npgsql =>
            {
                // C# enums stored as PostgreSQL enum types (labels in snake_case, e.g. 'active').
                npgsql.MapEnum<ProjectStatus>("project_status");
                npgsql.MapEnum<TimesheetStatus>("timesheet_status");
                npgsql.MapEnum<NotificationType>("notification_type");
                npgsql.MapEnum<AbsenceType>("absence_type");
                npgsql.MapEnum<AbsenceRequestStatus>("absence_request_status");
            })
            .UseSnakeCaseNamingConvention();

    /// <summary>
    /// Applies migrations and seeds required data. Called once at application startup.
    /// </summary>
    public static async Task InitializeDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var initializer = scope.ServiceProvider.GetRequiredService<DatabaseInitializer>();
        await initializer.InitializeAsync(cancellationToken);
    }
}

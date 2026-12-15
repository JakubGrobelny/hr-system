using HrSystem.Application.Common;
using HrSystem.Application.Common.Security;
using HrSystem.Domain.Employees;
using HrSystem.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HrSystem.Infrastructure.Persistence.Seeding;

/// <summary>A user account with its employee profile, created when it does not exist yet.</summary>
internal sealed record SeedUser(
    string Email,
    string FirstName,
    string LastName,
    string[] Roles,
    DateOnly HireDate,
    string? ManagerEmail = null);

/// <summary>
/// Applies pending migrations and seeds the data the application cannot work without:
/// roles, the initial administrator and (optionally) demo accounts and demo data.
/// </summary>
public sealed class DatabaseInitializer(
    AppDbContext db,
    IConfiguration configuration,
    UserManager<ApplicationUser> userManager,
    RoleManager<IdentityRole<Guid>> roleManager,
    IOptions<SeedOptions> options,
    TimeProvider timeProvider,
    DemoDataSeeder demoData,
    ILogger<DatabaseInitializer> logger)
{
    // Ordered so that a manager is created before the people reporting to them.
    private static readonly SeedUser[] DemoUsers =
    [
        new("hr@hr.local", "Anna", "Kowalska", [Roles.Employee, Roles.Hr], new DateOnly(2021, 3, 1)),
        new("manager@hr.local", "Piotr", "Nowak", [Roles.Employee, Roles.Manager], new DateOnly(2019, 9, 2)),
        new("employee@hr.local", "Jan", "Wiśniewski", [Roles.Employee], new DateOnly(2023, 2, 1), ManagerEmail: "manager@hr.local"),
    ];

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await MigrateAsync(cancellationToken);

        // Seeding, like the rest of the application, works with the application's own privileges.
        await SeedRolesAsync();
        await SeedAdministratorAsync();

        if (options.Value.DemoUsers)
        {
            await SeedDemoUsersAsync();
        }

        if (options.Value.DemoData)
        {
            await SeedDemoDataAsync(cancellationToken);
        }
    }

    /// <summary>
    /// Applies pending migrations through the migrations connection when one is configured: the
    /// application's own database role may not change the schema.
    /// </summary>
    private async Task MigrateAsync(CancellationToken cancellationToken)
    {
        var connectionString = configuration.GetConnectionString(DependencyInjection.MigrationsConnectionStringName);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            await db.Database.MigrateAsync(cancellationToken);
            return;
        }

        var options = new DbContextOptionsBuilder<AppDbContext>();
        options.UseDatabase(connectionString);
        await using var migrations = new AppDbContext(options.Options, timeProvider);
        await migrations.Database.MigrateAsync(cancellationToken);
    }

    private async Task SeedRolesAsync()
    {
        foreach (var role in Roles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                EnsureSucceeded(await roleManager.CreateAsync(new IdentityRole<Guid>(role)), $"create role '{role}'");
            }
        }
    }

    private async Task SeedAdministratorAsync()
    {
        var seed = options.Value;
        if (string.IsNullOrWhiteSpace(seed.AdminPassword))
        {
            logger.LogWarning("Seed:AdminPassword is not configured - the administrator account will not be created.");
            return;
        }

        await EnsureUserAsync(
            new SeedUser(seed.AdminEmail, "Administrator", "Systemu", [Roles.Employee, Roles.Admin], timeProvider.GetBusinessToday()),
            seed.AdminPassword);
    }

    private async Task SeedDemoUsersAsync()
    {
        var password = options.Value.DemoUsersPassword;
        if (string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("Seed:DemoUsersPassword is not configured - demo accounts will not be created.");
            return;
        }

        foreach (var demoUser in DemoUsers)
        {
            await EnsureUserAsync(demoUser, password);
        }
    }

    /// <summary>
    /// Adds the demo organization's accounts and its data, once: only to a database without teams,
    /// clients or projects, so that it never mixes with real data or runs twice.
    /// </summary>
    private async Task SeedDemoDataAsync(CancellationToken cancellationToken)
    {
        var password = options.Value.DemoUsersPassword;
        if (!options.Value.DemoUsers || string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("Seed:DemoData needs Seed:DemoUsers and Seed:DemoUsersPassword - demo data will not be created.");
            return;
        }

        if (await db.Teams.AnyAsync(cancellationToken)
            || await db.Clients.AnyAsync(cancellationToken)
            || await db.Projects.AnyAsync(cancellationToken))
        {
            logger.LogInformation("The database already has teams, clients or projects - demo data is not added.");
            return;
        }

        foreach (var account in DemoDataSeeder.Accounts(timeProvider.GetBusinessToday()))
        {
            await EnsureUserAsync(account, password);
        }

        await demoData.SeedAsync(options.Value.AdminEmail, cancellationToken);
    }

    private async Task EnsureUserAsync(SeedUser seed, string password)
    {
        if (await userManager.FindByEmailAsync(seed.Email) is not null)
        {
            return;
        }

        var employee = new Employee(seed.FirstName, seed.LastName, seed.Email, seed.HireDate);
        if (seed.ManagerEmail is not null)
        {
            employee.ReportTo(await db.Employees
                .Where(e => e.Email == seed.ManagerEmail)
                .Select(e => (Guid?)e.Id)
                .FirstOrDefaultAsync());
        }

        var user = new ApplicationUser
        {
            UserName = employee.Email,
            Email = employee.Email,
            EmailConfirmed = true,
            Employee = employee,
            EmployeeId = employee.Id,
        };

        EnsureSucceeded(await userManager.CreateAsync(user, password), $"create user '{seed.Email}'");
        EnsureSucceeded(await userManager.AddToRolesAsync(user, seed.Roles), $"assign roles to '{seed.Email}'");

        logger.LogInformation("Seeded user {Email} with roles {Roles}", seed.Email, string.Join(", ", seed.Roles));
    }

    private static void EnsureSucceeded(IdentityResult result, string operation)
    {
        if (!result.Succeeded)
        {
            var errors = string.Join("; ", result.Errors.Select(e => e.Description));
            throw new InvalidOperationException($"Database seeding failed to {operation}: {errors}");
        }
    }
}

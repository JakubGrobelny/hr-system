using HrSystem.Application.Employees;
using HrSystem.Application.Organization;
using HrSystem.Application.Projects;
using HrSystem.Application.TimeTracking;
using Microsoft.Extensions.DependencyInjection;

namespace HrSystem.Application;

public static class DependencyInjection
{
    /// <summary>
    /// Registers application services (use cases). Each functional module
    /// (time tracking, absences, projects, ...) registers its services here.
    /// </summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<EmployeeService>();
        services.AddScoped<EmployeeAdministrationService>();
        services.AddScoped<TeamService>();
        services.AddScoped<PositionService>();
        services.AddScoped<ClientService>();
        services.AddScoped<ProjectService>();
        services.AddScoped<TimeEntryRules>();
        services.AddScoped<TimeEntryService>();
        services.AddScoped<TimerService>();

        return services;
    }
}

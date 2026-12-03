using HrSystem.Application.Employees;
using HrSystem.Application.Organization;
using HrSystem.Application.Projects;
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

        return services;
    }
}

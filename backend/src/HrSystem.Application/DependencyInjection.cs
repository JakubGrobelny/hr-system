using HrSystem.Application.Absences;
using HrSystem.Application.Approvals;
using HrSystem.Application.Calendar;
using HrSystem.Application.SettlementPeriods;
using HrSystem.Application.Employees;
using HrSystem.Application.Notifications;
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
        services.AddScoped<TimesheetService>();
        services.AddScoped<MonthlyWorkTimeService>();
        services.AddScoped<Approvers>();
        services.AddScoped<ApprovalService>();
        services.AddScoped<DeputyService>();
        services.AddScoped<NotificationService>();
        services.AddScoped<CalendarService>();
        services.AddScoped<SettlementPeriodService>();
        services.AddScoped<LeaveBalances>();
        services.AddScoped<AbsenceRequestService>();
        services.AddScoped<AbsenceCalendarService>();
        services.AddScoped<LeaveAdministrationService>();

        return services;
    }
}

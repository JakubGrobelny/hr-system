using HrSystem.Application.TimeTracking;
using HrSystem.Domain.Absences;
using HrSystem.Domain.Approvals;
using HrSystem.Domain.Employees;
using HrSystem.Domain.Notifications;
using HrSystem.Domain.Organization;
using HrSystem.Domain.Projects;
using HrSystem.Domain.SettlementPeriods;
using HrSystem.Domain.TimeTracking;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace HrSystem.Application.Abstractions;

/// <summary>
/// Unit of work over the application's data. Implemented by the EF Core context
/// in the Infrastructure layer; application services depend only on this interface.
/// </summary>
public interface IAppDbContext
{
    DbSet<Employee> Employees { get; }

    DbSet<Team> Teams { get; }

    DbSet<Position> Positions { get; }

    DbSet<Client> Clients { get; }

    DbSet<Project> Projects { get; }

    DbSet<TimeEntry> TimeEntries { get; }

    DbSet<Timesheet> Timesheets { get; }

    /// <summary>Written by the database; read-only for the application.</summary>
    DbSet<TimesheetHistoryEntry> TimesheetHistory { get; }

    /// <summary>The view <c>weekly_work_time</c>.</summary>
    DbSet<WeeklyWorkTime> WeeklyWorkTimes { get; }

    DbSet<Notification> Notifications { get; }

    DbSet<ClosedPeriod> ClosedPeriods { get; }

    DbSet<AbsenceRequest> AbsenceRequests { get; }

    DbSet<LeaveAdjustment> LeaveAdjustments { get; }

    DbSet<DeputyAssignment> DeputyAssignments { get; }

    /// <summary>
    /// Database operations beyond the sets, e.g. an explicit transaction when one use case needs
    /// several <see cref="SaveChangesAsync"/> calls to succeed or fail together.
    /// </summary>
    DatabaseFacade Database { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Makes other leave requests for the employee's year wait until the current transaction ends
    /// (a transaction-level lock in the database). Call it inside an explicit transaction.
    /// </summary>
    Task LockLeaveBalanceAsync(Guid employeeId, int year, CancellationToken cancellationToken);
}

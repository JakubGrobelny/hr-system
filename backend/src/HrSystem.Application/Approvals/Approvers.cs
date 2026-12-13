using HrSystem.Application.Abstractions;
using HrSystem.Application.Common;
using HrSystem.Application.Common.Security;
using Microsoft.EntityFrameworkCore;

namespace HrSystem.Application.Approvals;

/// <summary>
/// Who decides on an employee's timesheets (and, later, absence requests). The rights come from the
/// organization structure, not from the Manager role: the decision belongs to the employee's direct
/// manager while the manager is employed. An employee without such a manager is handled by HR.
/// Nobody decides on their own requests.
/// </summary>
public sealed class Approvers(IAppDbContext db, ICurrentUser currentUser, IUserDirectory users, TimeProvider timeProvider)
{
    /// <summary>
    /// Ids of the employees whose requests the signed-in user decides on, as a query to compose
    /// with others. Former subordinates are included: their last requests may still wait.
    /// </summary>
    public IQueryable<Guid> EmployeesApprovedByCurrentUser()
    {
        if (currentUser.EmployeeId is not { } me)
        {
            return db.Employees.Where(_ => false).Select(e => e.Id);
        }

        var isHr = currentUser.IsInRole(Roles.Hr);
        var today = timeProvider.GetBusinessToday();

        return db.Employees
            .Where(e => e.Id != me
                        && (e.ManagerId == me
                            || (isHr && (e.ManagerId == null || e.Manager!.EmploymentEndDate < today))))
            .Select(e => e.Id);
    }

    public Task<bool> CurrentUserApprovesAsync(Guid employeeId, CancellationToken cancellationToken) =>
        EmployeesApprovedByCurrentUser().AnyAsync(id => id == employeeId, cancellationToken);

    /// <summary>Whether the signed-in user decides on anybody's requests: HR, or someone's manager.</summary>
    public async Task<bool> CurrentUserIsApproverAsync(CancellationToken cancellationToken) =>
        currentUser.IsInRole(Roles.Hr)
        || (currentUser.EmployeeId is { } me && await db.Employees.AnyAsync(e => e.ManagerId == me, cancellationToken));

    /// <summary>The people who decide on the employee's requests, e.g. to notify them about a new one.</summary>
    public async Task<IReadOnlyList<Guid>> GetApproverIdsAsync(Guid employeeId, CancellationToken cancellationToken)
    {
        var today = timeProvider.GetBusinessToday();
        var manager = await db.Employees
            .Where(e => e.Id == employeeId && e.Manager != null)
            .Select(e => new { e.Manager!.Id, e.Manager.EmploymentEndDate })
            .FirstOrDefaultAsync(cancellationToken);

        if (manager is not null && !(manager.EmploymentEndDate < today))
        {
            return [manager.Id];
        }

        var hrIds = await users.GetEmployeeIdsInRoleAsync(Roles.Hr, cancellationToken);
        return await db.Employees
            .Where(e => hrIds.Contains(e.Id) && e.Id != employeeId && (e.EmploymentEndDate == null || e.EmploymentEndDate >= today))
            .Select(e => e.Id)
            .ToListAsync(cancellationToken);
    }
}

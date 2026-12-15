using HrSystem.Application.Abstractions;
using HrSystem.Application.Common;
using HrSystem.Application.Common.Security;
using HrSystem.Domain.Approvals;
using Microsoft.EntityFrameworkCore;

namespace HrSystem.Application.Approvals;

/// <summary>
/// Who decides on an employee's timesheets and absence requests. The rights come from the
/// organization structure, not from the Manager role: the decision belongs to the employee's direct
/// manager while the manager is employed, and to the manager's deputy on the days of an active
/// deputy assignment (see <see cref="DeputyAssignment"/>). An employee without such a manager is
/// handled by HR. Nobody decides on their own requests.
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
        var principals = ActiveAssignments(today).Where(d => d.DeputyId == me).Select(d => (Guid?)d.PrincipalId);

        return db.Employees
            .Where(e => e.Id != me
                        && (e.ManagerId == me
                            || (principals.Contains(e.ManagerId) && !(e.Manager!.EmploymentEndDate < today))
                            || (isHr && (e.ManagerId == null || e.Manager!.EmploymentEndDate < today))))
            .Select(e => e.Id);
    }

    public Task<bool> CurrentUserApprovesAsync(Guid employeeId, CancellationToken cancellationToken) =>
        EmployeesApprovedByCurrentUser().AnyAsync(id => id == employeeId, cancellationToken);

    /// <summary>
    /// Whether the signed-in user decides on anybody's requests: HR, someone's manager, or a deputy
    /// standing in for someone today.
    /// </summary>
    public async Task<bool> CurrentUserIsApproverAsync(CancellationToken cancellationToken)
    {
        if (currentUser.IsInRole(Roles.Hr))
        {
            return true;
        }

        if (currentUser.EmployeeId is not { } me)
        {
            return false;
        }

        var today = timeProvider.GetBusinessToday();
        return await db.Employees.AnyAsync(e => e.ManagerId == me, cancellationToken)
               || await ActiveAssignments(today).AnyAsync(d => d.DeputyId == me, cancellationToken);
    }

    /// <summary>
    /// The people who decide on the employee's requests, e.g. to notify them about a new one: the
    /// manager and their active deputy, or HR.
    /// </summary>
    public async Task<IReadOnlyList<Guid>> GetApproverIdsAsync(Guid employeeId, CancellationToken cancellationToken)
    {
        var today = timeProvider.GetBusinessToday();
        var manager = await db.Employees
            .Where(e => e.Id == employeeId && e.Manager != null)
            .Select(e => new { e.Manager!.Id, e.Manager.EmploymentEndDate })
            .FirstOrDefaultAsync(cancellationToken);

        if (manager is not null && !(manager.EmploymentEndDate < today))
        {
            var deputyIds = await ActiveAssignments(today)
                .Where(d => d.PrincipalId == manager.Id && d.DeputyId != employeeId)
                .Select(d => d.DeputyId)
                .ToListAsync(cancellationToken);
            return [manager.Id, .. deputyIds];
        }

        var hrIds = await users.GetEmployeeIdsInRoleAsync(Roles.Hr, cancellationToken);
        return await db.Employees
            .Where(e => hrIds.Contains(e.Id) && e.Id != employeeId && (e.EmploymentEndDate == null || e.EmploymentEndDate >= today))
            .Select(e => e.Id)
            .ToListAsync(cancellationToken);
    }

    /// <summary>Assignments giving their deputy rights today: not revoked, and the deputy is employed.</summary>
    private IQueryable<DeputyAssignment> ActiveAssignments(DateOnly today) =>
        db.DeputyAssignments.Where(d => d.RevokedAt == null
                                        && d.StartDate <= today
                                        && d.EndDate >= today
                                        && (d.Deputy!.EmploymentEndDate == null || d.Deputy.EmploymentEndDate >= today));
}

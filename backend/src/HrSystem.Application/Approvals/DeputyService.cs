using System.Linq.Expressions;
using HrSystem.Application.Abstractions;
using HrSystem.Application.Common;
using HrSystem.Application.Common.Exceptions;
using HrSystem.Application.Common.Security;
using HrSystem.Application.Notifications;
using HrSystem.Domain.Approvals;
using HrSystem.Domain.Common;
using HrSystem.Domain.Notifications;
using Microsoft.EntityFrameworkCore;

namespace HrSystem.Application.Approvals;

/// <summary>
/// Deputy assignments: a manager names a deputy who decides on their direct reports' requests for a
/// period, e.g. during the manager's leave (see <see cref="Approvers"/>). The manager assigns their own
/// deputies; HR assigns anyone's. The deputy is notified when assigned and when revoked.
/// </summary>
public sealed class DeputyService(
    IAppDbContext db,
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    NotificationService notifications)
{
    /// <summary>The signed-in user's assignments that have not ended or been revoked.</summary>
    public async Task<MyDeputiesDto> GetMineAsync(CancellationToken cancellationToken)
    {
        var me = CurrentEmployeeId();
        var today = timeProvider.GetBusinessToday();

        var canAssign = await db.Employees.AnyAsync(
            e => e.ManagerId == me && (e.EmploymentEndDate == null || e.EmploymentEndDate >= today), cancellationToken);
        var current = await FindAsync(
            d => (d.PrincipalId == me || d.DeputyId == me) && d.RevokedAt == null && d.EndDate >= today, cancellationToken);

        return new MyDeputiesDto(
            canAssign,
            current.Where(d => d.Principal.Id == me).ToList(),
            current.Where(d => d.Deputy.Id == me).ToList());
    }

    /// <summary>
    /// All assignments, for HR: by default those that have not ended or been revoked; with
    /// <paramref name="includePast"/> also the history.
    /// </summary>
    public Task<List<DeputyAssignmentDto>> GetAllAsync(bool includePast, CancellationToken cancellationToken)
    {
        var today = timeProvider.GetBusinessToday();
        return includePast
            ? FindAsync(_ => true, cancellationToken)
            : FindAsync(d => d.RevokedAt == null && d.EndDate >= today, cancellationToken);
    }

    /// <summary>An assignment, visible to its principal and deputy and to HR; for anyone else it does not exist.</summary>
    public async Task<DeputyAssignmentDto> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var me = CurrentEmployeeId();
        var assignment = (await FindAsync(d => d.Id == id, cancellationToken)).SingleOrDefault();
        if (assignment is null || !(assignment.Principal.Id == me || assignment.Deputy.Id == me || IsHr))
        {
            throw new NotFoundException(nameof(DeputyAssignment), id);
        }

        return assignment;
    }

    public async Task<DeputyAssignmentDto> CreateAsync(CreateDeputyAssignmentRequest request, CancellationToken cancellationToken)
    {
        var me = CurrentEmployeeId();
        var principalId = request.PrincipalId ?? me;
        var (deputyId, startDate, endDate) = (request.DeputyId!.Value, request.StartDate!.Value, request.EndDate!.Value);
        var today = timeProvider.GetBusinessToday();

        if (principalId != me && !IsHr)
        {
            throw new ForbiddenAccessException("Only HR can assign deputies to other employees.");
        }

        if (startDate < today)
        {
            throw new DomainException("A deputy assignment cannot start in the past.");
        }

        // Validates the period and that the deputy is someone else.
        var assignment = new DeputyAssignment(principalId, deputyId, startDate, endDate, me, timeProvider.GetUtcNow());

        var people = await db.Employees
            .Where(e => e.Id == principalId || e.Id == deputyId)
            .Select(e => new { e.Id, e.HireDate, e.EmploymentEndDate })
            .ToListAsync(cancellationToken);
        var principal = people.SingleOrDefault(e => e.Id == principalId)
                        ?? throw new DomainException("The selected employee does not exist.");
        var deputy = people.SingleOrDefault(e => e.Id == deputyId)
                     ?? throw new DomainException("The selected deputy does not exist.");

        if (principal.EmploymentEndDate < startDate)
        {
            throw new DomainException("The employment of the person to stand in for ends before the assignment starts.");
        }

        if (deputy.HireDate > startDate || deputy.EmploymentEndDate < endDate)
        {
            throw new DomainException("The deputy has to be employed for the whole period.");
        }

        // Also enforced by the exclusion constraint ex_deputy_assignments_no_overlap.
        if (await db.DeputyAssignments.AnyAsync(
                d => d.PrincipalId == principalId && d.RevokedAt == null && d.StartDate <= endDate && d.EndDate >= startDate,
                cancellationToken))
        {
            throw new ConflictException("A deputy is already assigned for a part of this period.");
        }

        db.DeputyAssignments.Add(assignment);
        notifications.NotifyAboutDeputyAssignment(Recipients(assignment, me), NotificationType.DeputyAssigned, me, assignment.Id);
        await db.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(assignment.Id, cancellationToken);
    }

    /// <summary>Ends an active assignment now, or cancels an upcoming one: by the principal or HR.</summary>
    public async Task<DeputyAssignmentDto> RevokeAsync(Guid id, CancellationToken cancellationToken)
    {
        var me = CurrentEmployeeId();
        var assignment = await db.DeputyAssignments.FirstOrDefaultAsync(d => d.Id == id, cancellationToken);
        if (assignment is null || !(assignment.PrincipalId == me || assignment.DeputyId == me || IsHr))
        {
            throw new NotFoundException(nameof(DeputyAssignment), id);
        }

        if (assignment.PrincipalId != me && !IsHr)
        {
            throw new ForbiddenAccessException("Only the person the deputy stands in for, or HR, can revoke the assignment.");
        }

        assignment.Revoke(me, timeProvider.GetBusinessToday(), timeProvider.GetUtcNow());
        notifications.NotifyAboutDeputyAssignment(Recipients(assignment, me), NotificationType.DeputyRevoked, me, assignment.Id);
        await db.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(id, cancellationToken);
    }

    /// <summary>The deputy, and the principal too when someone else (HR) made the change.</summary>
    private static IEnumerable<Guid> Recipients(DeputyAssignment assignment, Guid actorId) =>
        assignment.PrincipalId == actorId ? [assignment.DeputyId] : [assignment.DeputyId, assignment.PrincipalId];

    private bool IsHr => currentUser.IsInRole(Roles.Hr);

    private async Task<List<DeputyAssignmentDto>> FindAsync(
        Expression<Func<DeputyAssignment, bool>> predicate, CancellationToken cancellationToken)
    {
        var me = CurrentEmployeeId();
        var today = timeProvider.GetBusinessToday();

        var assignments = await db.DeputyAssignments
            .AsNoTracking()
            .Where(predicate)
            .OrderBy(d => d.StartDate)
            .ThenBy(d => d.CreatedAt)
            .Select(d => new
            {
                d.Id,
                Principal = new EntityRef(d.Principal!.Id, d.Principal.FirstName + " " + d.Principal.LastName),
                Deputy = new EntityRef(d.Deputy!.Id, d.Deputy.FirstName + " " + d.Deputy.LastName),
                d.StartDate,
                d.EndDate,
                CreatedBy = new EntityRef(d.CreatedBy!.Id, d.CreatedBy.FirstName + " " + d.CreatedBy.LastName),
                d.CreatedAt,
                d.RevokedAt,
                RevokedBy = d.RevokedBy == null ? null : new EntityRef(d.RevokedBy.Id, d.RevokedBy.FirstName + " " + d.RevokedBy.LastName),
            })
            .ToListAsync(cancellationToken);

        return assignments
            .Select(d =>
            {
                var status = DeputyAssignment.StatusOn(d.StartDate, d.EndDate, d.RevokedAt is not null, today);
                return new DeputyAssignmentDto(
                    d.Id,
                    d.Principal,
                    d.Deputy,
                    d.StartDate,
                    d.EndDate,
                    status,
                    d.CreatedBy,
                    d.CreatedAt,
                    d.RevokedAt,
                    d.RevokedBy,
                    CanRevoke: (d.Principal.Id == me || IsHr)
                               && status is DeputyAssignmentStatus.Upcoming or DeputyAssignmentStatus.Active);
            })
            .ToList();
    }

    private Guid CurrentEmployeeId() =>
        currentUser.EmployeeId ?? throw new ForbiddenAccessException("The signed-in user is not linked to an employee profile.");
}

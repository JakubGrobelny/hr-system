using System.ComponentModel.DataAnnotations;
using HrSystem.Application.Abstractions;
using HrSystem.Application.Approvals;
using HrSystem.Application.Calendar;
using HrSystem.Application.Common;
using HrSystem.Application.Common.Security;
using HrSystem.Domain.Absences;
using Microsoft.EntityFrameworkCore;

namespace HrSystem.Application.Absences;

/// <summary>
/// Days from <see cref="From"/> to <see cref="To"/> (inclusive, at most a year) of the employees of
/// a team, or of the whole company when <see cref="TeamId"/> is left out.
/// </summary>
public sealed record AbsenceCalendarQuery([Required] DateOnly? From, [Required] DateOnly? To, Guid? TeamId) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext) => CalendarRangeQuery.ValidateRange(From, To);
}

/// <summary>Who is away and when, from <see cref="From"/> to <see cref="To"/>.</summary>
/// <param name="Employees">Everyone employed on a day of the range, by last name, with or without absences.</param>
public sealed record AbsenceCalendarDto(DateOnly From, DateOnly To, IReadOnlyList<AbsenceCalendarRowDto> Employees);

/// <param name="CanSeeDetails">
/// Whether the signed-in user sees the employee's pending requests and the types of their absences:
/// the employee, the people who decide on their requests, and HR do. Anyone else sees only that the
/// employee will be away, once it is approved, as the type may reveal e.g. an illness.
/// </param>
/// <param name="CanReview">Whether the signed-in user decides on the employee's requests, and so can open them.</param>
/// <param name="Absences">
/// Absences with a day in the range, by start date: approved ones, and pending ones as <see cref="CanSeeDetails"/> allows.
/// </param>
public sealed record AbsenceCalendarRowDto(
    EntityRef Employee,
    EntityRef? Team,
    bool CanSeeDetails,
    bool CanReview,
    IReadOnlyList<AbsenceCalendarEntryDto> Absences);

/// <param name="StartDate">The whole period, also where it reaches beyond the range.</param>
/// <param name="Type">Null when the signed-in user may not see it (see <see cref="AbsenceCalendarRowDto.CanSeeDetails"/>).</param>
/// <param name="Status">Approved, or pending: requested, but not decided yet.</param>
public sealed record AbsenceCalendarEntryDto(
    Guid Id,
    DateOnly StartDate,
    DateOnly EndDate,
    AbsenceType? Type,
    AbsenceRequestStatus Status);

/// <summary>
/// The absence calendar: who in a team, or in the company, is away when. Every signed-in user sees
/// everyone's approved absences; pending requests and the types only as
/// <see cref="AbsenceCalendarRowDto.CanSeeDetails"/> allows. Comments and decisions stay with the
/// request (see <see cref="AbsenceRequestService"/>).
/// </summary>
public sealed class AbsenceCalendarService(IAppDbContext db, ICurrentUser currentUser, Approvers approvers)
{
    public async Task<AbsenceCalendarDto> GetAsync(AbsenceCalendarQuery query, CancellationToken cancellationToken)
    {
        var (from, to) = (query.From!.Value, query.To!.Value);
        var me = currentUser.EmployeeId;
        var isHr = currentUser.IsInRole(Roles.Hr);
        var reviewed = approvers.EmployeesApprovedByCurrentUser();

        var employees = db.Employees.Where(e => e.HireDate <= to && !(e.EmploymentEndDate < from));
        if (query.TeamId is { } teamId)
        {
            employees = employees.Where(e => e.TeamId == teamId);
        }

        var rows = await employees
            .AsNoTracking()
            .OrderBy(e => e.LastName)
            .ThenBy(e => e.FirstName)
            .Select(e => new
            {
                Employee = new EntityRef(e.Id, e.FirstName + " " + e.LastName),
                Team = e.Team == null ? null : new EntityRef(e.Team.Id, e.Team.Name),
                CanReview = reviewed.Contains(e.Id),
            })
            .ToListAsync(cancellationToken);

        var employeeIds = employees.Select(e => e.Id);
        var absences = (await db.AbsenceRequests
                .AsNoTracking()
                .Where(r => (r.Status == AbsenceRequestStatus.Pending || r.Status == AbsenceRequestStatus.Approved)
                            && r.StartDate <= to
                            && r.EndDate >= from
                            && employeeIds.Contains(r.EmployeeId))
                .OrderBy(r => r.StartDate)
                .Select(r => new { r.Id, r.EmployeeId, r.StartDate, r.EndDate, r.Type, r.Status })
                .ToListAsync(cancellationToken))
            .ToLookup(r => r.EmployeeId);

        return new AbsenceCalendarDto(
            from,
            to,
            rows.Select(row =>
                {
                    var canSeeDetails = row.Employee.Id == me || isHr || row.CanReview;
                    return new AbsenceCalendarRowDto(
                        row.Employee,
                        row.Team,
                        canSeeDetails,
                        row.CanReview,
                        absences[row.Employee.Id]
                            .Where(r => canSeeDetails || r.Status == AbsenceRequestStatus.Approved)
                            .Select(r => new AbsenceCalendarEntryDto(r.Id, r.StartDate, r.EndDate, canSeeDetails ? r.Type : null, r.Status))
                            .ToList());
                })
                .ToList());
    }
}

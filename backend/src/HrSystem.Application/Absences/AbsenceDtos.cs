using System.ComponentModel.DataAnnotations;
using HrSystem.Application.Common;
using HrSystem.Domain.Absences;
using HrSystem.LaborLaw;

namespace HrSystem.Application.Absences;

/// <summary>An absence request, for its employee or an approver.</summary>
/// <param name="WorkingDays">The working days of the period: the days of leave it takes.</param>
/// <param name="Comment">The employee's note for the approver.</param>
/// <param name="CreatedAt">When it was submitted.</param>
/// <param name="DecisionComment">Why it was rejected.</param>
/// <param name="CanCancel">Whether the signed-in user (its employee) can withdraw it now.</param>
/// <param name="CanDecide">Whether the signed-in user can approve or reject it now.</param>
public sealed record AbsenceRequestDto(
    Guid Id,
    EntityRef Employee,
    AbsenceType Type,
    DateOnly StartDate,
    DateOnly EndDate,
    int WorkingDays,
    string? Comment,
    AbsenceRequestStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? DecidedAt,
    EntityRef? DecidedBy,
    string? DecisionComment,
    DateTimeOffset? CancelledAt,
    bool CanCancel,
    bool CanDecide);

/// <summary>A request waiting for the approver's decision.</summary>
/// <param name="RemainingDays">
/// For annual leave and leave on demand: the employee's annual leave left in the request's year,
/// this request already deducted.
/// </param>
public sealed record PendingAbsenceRequestDto(
    Guid Id,
    EntityRef Employee,
    AbsenceType Type,
    DateOnly StartDate,
    DateOnly EndDate,
    int WorkingDays,
    string? Comment,
    DateTimeOffset CreatedAt,
    int? RemainingDays);

/// <summary>An employee's annual leave in a year, as of a day of that year.</summary>
/// <param name="AsOf">The day it was computed for: today, kept within the year.</param>
/// <param name="AnnualDays">The annual entitlement for the employee's seniority: 20 or 26 days.</param>
/// <param name="EntitledDays">The leave the employee is entitled to by <see cref="AsOf"/>: prorated or accrued.</param>
/// <param name="EntitledDaysAtYearEnd">The same at the end of the year; more than <see cref="EntitledDays"/> while leave accrues.</param>
/// <param name="Months">The months <see cref="EntitledDays"/> was computed from.</param>
/// <param name="HigherEntitlementFrom">The day seniority reaches 10 years, from which the annual leave is 26 days.</param>
/// <param name="AdjustmentDays">HR's corrections, e.g. leave carried over from the previous year.</param>
/// <param name="UsedDays">Days of approved annual leave and leave on demand.</param>
/// <param name="PendingDays">Days of such requests waiting for a decision; they are deducted already.</param>
/// <param name="RemainingDays">Entitled days and corrections, less used and pending days.</param>
/// <param name="OnDemandDays">Days of leave on demand taken or requested in the year (a part of the used and pending days).</param>
/// <param name="ChildCareDays">Days of child care leave taken or requested in the year.</param>
public sealed record LeaveBalanceDto(
    int Year,
    DateOnly AsOf,
    int AnnualDays,
    int EntitledDays,
    int EntitledDaysAtYearEnd,
    LeaveEntitlementBasis Basis,
    int Months,
    DateOnly HigherEntitlementFrom,
    int AdjustmentDays,
    int UsedDays,
    int PendingDays,
    int RemainingDays,
    int OnDemandDays,
    int OnDemandLimit,
    int ChildCareDays,
    int ChildCareLimit);

public sealed record LeaveAdjustmentDto(Guid Id, int Year, int Days, string Reason, EntityRef CreatedBy, DateTimeOffset CreatedAt);

/// <summary>An employee's leave in a year, as HR sees it: the balance, HR's corrections and all requests.</summary>
public sealed record EmployeeLeaveDto(
    EntityRef Employee,
    LeaveBalanceDto Balance,
    IReadOnlyList<LeaveAdjustmentDto> Adjustments,
    IReadOnlyList<AbsenceRequestDto> Requests);

/// <param name="Comment">A note for the approver; optional.</param>
public sealed record CreateAbsenceRequest(
    [Required] AbsenceType? Type,
    [Required] DateOnly? StartDate,
    [Required] DateOnly? EndDate,
    [MaxLength(AbsenceRequest.CommentMaxLength)] string? Comment);

public sealed record RejectAbsenceRequest([Required, MaxLength(AbsenceRequest.CommentMaxLength)] string Comment);

/// <param name="Days">Days added (positive) or taken away (negative).</param>
public sealed record CreateLeaveAdjustmentRequest(
    [Range(-LeaveAdjustment.MaxDays, LeaveAdjustment.MaxDays)] int Days,
    [Required, MaxLength(LeaveAdjustment.ReasonMaxLength)] string Reason);

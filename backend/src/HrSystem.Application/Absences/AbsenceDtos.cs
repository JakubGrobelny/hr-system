using System.ComponentModel.DataAnnotations;
using HrSystem.Application.Common;
using HrSystem.Domain.Absences;
using HrSystem.LaborLaw;

namespace HrSystem.Application.Absences;

/// <summary>An absence request, for its employee or an approver.</summary>
/// <param name="WorkingDays">The working days of the period: the days it takes.</param>
/// <param name="WorkingMinutes">
/// The employee's working time on those days, as when it was requested: the leave it takes.
/// </param>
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
    int WorkingMinutes,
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
/// <param name="WorkingMinutes">The employee's working time on the days of the absence.</param>
/// <param name="DailyMinutes">The employee's working day now: 8 hours times their working time fraction.</param>
/// <param name="RemainingMinutes">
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
    int WorkingMinutes,
    string? Comment,
    DateTimeOffset CreatedAt,
    int DailyMinutes,
    int? RemainingMinutes);

/// <summary>
/// An employee's annual leave in a year, as of a day of that year. Leave is counted in minutes: a day
/// of the entitlement is 8 hours (art. 154² §2), and a day off takes the hours the employee would
/// have worked on it (art. 154² §1), so part-time employees get as many days off as full-time ones.
/// </summary>
/// <param name="AsOf">The day it was computed for: today, kept within the year.</param>
/// <param name="WorkingTimeNumerator">The employee's working time fraction, e.g. 3 of 3/4.</param>
/// <param name="WorkingTimeDenominator">The denominator of the fraction, e.g. 4 of 3/4.</param>
/// <param name="DailyMinutes">The employee's working day: 8 hours times the fraction; what a day off takes.</param>
/// <param name="AnnualDays">The annual entitlement of full-time work for the employee's seniority: 20 or 26 days.</param>
/// <param name="EntitledDays">
/// The days of leave, at 8 hours, the employee is entitled to by <see cref="AsOf"/>: prorated or accrued,
/// and proportional to the working time.
/// </param>
/// <param name="EntitledMinutes"><see cref="EntitledDays"/> in minutes.</param>
/// <param name="EntitledMinutesAtYearEnd">The same at the end of the year; more than <see cref="EntitledMinutes"/> while leave accrues.</param>
/// <param name="Months">The months <see cref="EntitledDays"/> was computed from.</param>
/// <param name="HigherEntitlementFrom">The day seniority reaches 10 years, from which the annual leave is 26 days.</param>
/// <param name="AdjustmentMinutes">HR's corrections, e.g. leave carried over from the previous year.</param>
/// <param name="UsedMinutes">Approved annual leave and leave on demand.</param>
/// <param name="PendingMinutes">Such requests waiting for a decision; they are deducted already.</param>
/// <param name="RemainingMinutes">Entitled minutes and corrections, less used and pending ones.</param>
/// <param name="OnDemandDays">Days of leave on demand taken or requested in the year (a part of the used and pending leave).</param>
/// <param name="ChildCareDays">Days of child care leave taken or requested in the year.</param>
public sealed record LeaveBalanceDto(
    int Year,
    DateOnly AsOf,
    int WorkingTimeNumerator,
    int WorkingTimeDenominator,
    int DailyMinutes,
    int AnnualDays,
    int EntitledDays,
    int EntitledMinutes,
    int EntitledMinutesAtYearEnd,
    LeaveEntitlementBasis Basis,
    int Months,
    DateOnly HigherEntitlementFrom,
    int AdjustmentMinutes,
    int UsedMinutes,
    int PendingMinutes,
    int RemainingMinutes,
    int OnDemandDays,
    int OnDemandLimit,
    int ChildCareDays,
    int ChildCareLimit);

/// <param name="Minutes">Minutes of leave added (positive) or taken away (negative).</param>
public sealed record LeaveAdjustmentDto(Guid Id, int Year, int Minutes, string Reason, EntityRef CreatedBy, DateTimeOffset CreatedAt);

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

/// <param name="Minutes">Minutes of leave added (positive) or taken away (negative); a day of leave is 480.</param>
public sealed record CreateLeaveAdjustmentRequest(
    [Range(-LeaveAdjustment.MaxMinutes, LeaveAdjustment.MaxMinutes)] int Minutes,
    [Required, MaxLength(LeaveAdjustment.ReasonMaxLength)] string Reason);

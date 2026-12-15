namespace HrSystem.Api.Tests;

// Minimal copies of API response shapes, kept independent from the production types
// so that the tests detect accidental changes in the public contract.
internal sealed record CurrentUser(Guid Id, string Email, Guid EmployeeId, string FirstName, string LastName, string[] Roles);

internal sealed record Ref(Guid Id, string Name);

internal sealed record Employee(
    Guid Id, string FirstName, string LastName, string Email, bool IsActive, Ref? Team, Ref? Position, Ref? Manager);

internal sealed record EmployeeRecord(
    Guid Id,
    string FirstName,
    string LastName,
    string Email,
    bool IsActive,
    Ref? Team,
    Ref? Position,
    Ref? Manager,
    DateOnly HireDate,
    DateOnly? EmploymentEndDate,
    int PriorSeniorityMonths,
    bool IsFirstJob,
    int WorkingTimeNumerator,
    int WorkingTimeDenominator);

internal sealed record Team(Guid Id, string Name, string? Description, int MemberCount);

internal sealed record Position(Guid Id, string Name, int EmployeeCount);

internal sealed record Client(Guid Id, string Name, int ProjectCount);

internal sealed record ProjectSummary(
    Guid Id, string Name, Ref Client, string Status, Ref Owner, int MemberCount, bool IsMember, bool CanManage);

internal sealed record Project(
    Guid Id,
    string Name,
    string? Description,
    Ref Client,
    string Status,
    Ref Owner,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ClosedAt,
    DateTimeOffset? ArchivedAt,
    bool IsMember,
    bool CanManage,
    Employee[] Members);

internal sealed record TimeTrackingProject(Guid Id, string Name, Ref Client);

internal sealed record TimeEntry(
    Guid Id,
    Ref Project,
    Ref Client,
    string Description,
    DateOnly Date,
    TimeOnly StartTime,
    TimeOnly? EndTime,
    DateTimeOffset StartedAt,
    DateTimeOffset? EndedAt,
    int? DurationSeconds,
    bool IsEditable,
    bool IsRunning);

internal sealed record TimesheetHistory(string Status, DateTimeOffset ChangedAt, Ref ChangedBy, string? Comment);

internal sealed record Timesheet(
    Guid? Id,
    Ref Employee,
    DateOnly WeekStart,
    string? Status,
    DateTimeOffset? SubmittedAt,
    DateTimeOffset? DecidedAt,
    Ref? DecidedBy,
    string? DecisionComment,
    long TotalSeconds,
    TimesheetHistory[] History);

internal sealed record TimesheetSummary(Guid Id, Ref Employee, DateOnly WeekStart, string Status, DateTimeOffset SubmittedAt, long TotalSeconds);

internal sealed record TimesheetDetail(Timesheet Timesheet, TimeEntry[] Entries, bool CanDecide);

internal sealed record NotificationTimesheet(Guid Id, DateOnly WeekStart, Ref Employee);

internal sealed record NotificationAbsenceRequest(Guid Id, string Type, DateOnly StartDate, DateOnly EndDate, Ref Employee);

internal sealed record Notification(
    Guid Id,
    string Type,
    DateTimeOffset CreatedAt,
    bool IsRead,
    Ref Actor,
    NotificationTimesheet? Timesheet,
    NotificationAbsenceRequest? AbsenceRequest,
    NotificationDeputyAssignment? DeputyAssignment);

internal sealed record NotificationDeputyAssignment(Guid Id, Ref Principal, Ref Deputy, DateOnly StartDate, DateOnly EndDate);

internal sealed record DeputyAssignment(
    Guid Id,
    Ref Principal,
    Ref Deputy,
    DateOnly StartDate,
    DateOnly EndDate,
    string Status,
    Ref CreatedBy,
    DateTimeOffset CreatedAt,
    DateTimeOffset? RevokedAt,
    Ref? RevokedBy,
    bool CanRevoke);

internal sealed record MyDeputies(bool CanAssign, DeputyAssignment[] AsPrincipal, DeputyAssignment[] AsDeputy);

internal sealed record NotificationList(Notification[] Items, int UnreadCount);

internal sealed record ApprovalSummary(bool IsApprover, int PendingTimesheets, int PendingAbsenceRequests);

internal sealed record AbsenceRequest(
    Guid Id,
    Ref Employee,
    string Type,
    DateOnly StartDate,
    DateOnly EndDate,
    int WorkingDays,
    int WorkingMinutes,
    string? Comment,
    string Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? DecidedAt,
    Ref? DecidedBy,
    string? DecisionComment,
    DateTimeOffset? CancelledAt,
    bool CanCancel,
    bool CanDecide);

internal sealed record AbsenceCalendar(DateOnly From, DateOnly To, AbsenceCalendarRow[] Employees);

internal sealed record AbsenceCalendarRow(Ref Employee, Ref? Team, bool CanSeeDetails, bool CanReview, AbsenceCalendarEntry[] Absences);

internal sealed record AbsenceCalendarEntry(Guid Id, DateOnly StartDate, DateOnly EndDate, string? Type, string Status);

internal sealed record PendingAbsenceRequest(
    Guid Id,
    Ref Employee,
    string Type,
    DateOnly StartDate,
    DateOnly EndDate,
    int WorkingDays,
    int WorkingMinutes,
    string? Comment,
    DateTimeOffset CreatedAt,
    int DailyMinutes,
    int? RemainingMinutes);

internal sealed record LeaveBalance(
    int Year,
    DateOnly AsOf,
    int WorkingTimeNumerator,
    int WorkingTimeDenominator,
    int DailyMinutes,
    int AnnualDays,
    int EntitledDays,
    int EntitledMinutes,
    int EntitledMinutesAtYearEnd,
    string Basis,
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

internal sealed record LeaveAdjustment(Guid Id, int Year, int Minutes, string Reason, Ref CreatedBy, DateTimeOffset CreatedAt);

internal sealed record MonthlyWorkTime(
    int Year,
    int Month,
    int WorkingDays,
    int WorkingTimeNumerator,
    int WorkingTimeDenominator,
    int NormMinutes,
    int AbsenceMinutes,
    long WorkedSeconds);

internal sealed record EmployeeLeave(Ref Employee, LeaveBalance Balance, LeaveAdjustment[] Adjustments, AbsenceRequest[] Requests);

internal sealed record Holiday(DateOnly Date, string Name);

internal sealed record SettlementPeriod(
    int Year,
    int Month,
    DateOnly StartDate,
    DateOnly EndDate,
    int WorkingDays,
    int NormHours,
    Holiday[] Holidays,
    DateTimeOffset? ClosedAt,
    Ref? ClosedBy,
    int PendingTimesheets,
    int RunningTimers,
    int PendingAbsenceRequests,
    bool CanClose);

internal sealed record CalendarDay(DateOnly Date, bool IsWorkingDay, string? Holiday, bool IsPeriodClosed);

internal sealed record UserSummary(Guid Id, string Email, Guid EmployeeId, string FullName, string[] Roles, bool IsLockedOut);

internal sealed record Problem(string? Title, int? Status, string? Detail);

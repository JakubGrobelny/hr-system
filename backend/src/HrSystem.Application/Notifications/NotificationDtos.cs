using HrSystem.Application.Common;
using HrSystem.Domain.Absences;
using HrSystem.Domain.Notifications;

namespace HrSystem.Application.Notifications;

/// <summary>
/// A notification. The client builds the message and the link from <see cref="Type"/> and the
/// record it is about.
/// </summary>
/// <param name="Actor">Who caused it, e.g. the employee who submitted a timesheet.</param>
/// <param name="Timesheet">For timesheet notifications.</param>
/// <param name="AbsenceRequest">For absence notifications.</param>
/// <param name="DeputyAssignment">For deputy notifications.</param>
public sealed record NotificationDto(
    Guid Id,
    NotificationType Type,
    DateTimeOffset CreatedAt,
    bool IsRead,
    EntityRef Actor,
    NotificationTimesheetDto? Timesheet,
    NotificationAbsenceRequestDto? AbsenceRequest,
    NotificationDeputyAssignmentDto? DeputyAssignment);

public sealed record NotificationTimesheetDto(Guid Id, DateOnly WeekStart, EntityRef Employee);

public sealed record NotificationAbsenceRequestDto(Guid Id, AbsenceType Type, DateOnly StartDate, DateOnly EndDate, EntityRef Employee);

public sealed record NotificationDeputyAssignmentDto(Guid Id, EntityRef Principal, EntityRef Deputy, DateOnly StartDate, DateOnly EndDate);

/// <param name="Items">The newest notifications, read or not.</param>
/// <param name="UnreadCount">All unread notifications, including those not in <paramref name="Items"/>.</param>
public sealed record NotificationListDto(IReadOnlyList<NotificationDto> Items, int UnreadCount);

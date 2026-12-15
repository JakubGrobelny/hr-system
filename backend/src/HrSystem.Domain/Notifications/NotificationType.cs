namespace HrSystem.Domain.Notifications;

/// <summary>What a notification is about. Stored as the PostgreSQL enum type <c>notification_type</c>.</summary>
public enum NotificationType
{
    /// <summary>To the approvers: an employee's timesheet waits for their decision.</summary>
    TimesheetSubmitted,

    /// <summary>To the employee: their timesheet has been approved.</summary>
    TimesheetApproved,

    /// <summary>To the employee: their timesheet has been rejected and needs corrections.</summary>
    TimesheetRejected,

    /// <summary>To the approvers: an employee's absence request waits for their decision.</summary>
    AbsenceRequested,

    /// <summary>To the employee: their absence request has been approved.</summary>
    AbsenceApproved,

    /// <summary>To the employee: their absence request has been rejected.</summary>
    AbsenceRejected,

    /// <summary>To the approvers: an employee has cancelled an approved absence.</summary>
    AbsenceCancelled,

    /// <summary>To the deputy (and the principal, if HR assigned them): a deputy has been assigned.</summary>
    DeputyAssigned,

    /// <summary>To the deputy (and the principal, if HR revoked it): a deputy assignment has been revoked.</summary>
    DeputyRevoked,
}

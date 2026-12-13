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
}

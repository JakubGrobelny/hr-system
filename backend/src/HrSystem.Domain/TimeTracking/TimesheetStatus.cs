namespace HrSystem.Domain.TimeTracking;

/// <summary>
/// Approval state of a weekly timesheet. Stored as the PostgreSQL enum type <c>timesheet_status</c>.
/// A week that has not been submitted has no timesheet yet.
/// <code>
/// (not submitted) ──submit──▶ Submitted ──approve──▶ Approved
///                               ▲    │
///                    resubmit   │    │ reject
///                               └── Rejected
/// </code>
/// </summary>
public enum TimesheetStatus
{
    /// <summary>Waiting for the approver's decision; the week's entries are locked.</summary>
    Submitted,

    /// <summary>Accepted by the approver; the week's entries stay locked.</summary>
    Approved,

    /// <summary>Sent back with a comment; the entries can be corrected and the timesheet submitted again.</summary>
    Rejected,
}

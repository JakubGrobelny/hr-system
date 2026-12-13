namespace HrSystem.Domain.Absences;

/// <summary>
/// State of an absence request. Stored as the PostgreSQL enum type <c>absence_request_status</c>.
/// <code>
/// Pending ──approve──▶ Approved
///    │  └───reject──▶ Rejected
///    └─cancel─▶ Cancelled ◀─cancel (before the absence starts)─ Approved
/// </code>
/// </summary>
public enum AbsenceRequestStatus
{
    /// <summary>Waiting for the approver's decision; its days already count as used.</summary>
    Pending,

    /// <summary>Granted by the approver.</summary>
    Approved,

    /// <summary>Refused by the approver, with a reason.</summary>
    Rejected,

    /// <summary>Withdrawn by the employee; its days are free again.</summary>
    Cancelled,
}

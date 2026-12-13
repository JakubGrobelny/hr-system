using HrSystem.Application.Abstractions;
using HrSystem.Domain.TimeTracking;
using Microsoft.EntityFrameworkCore;

namespace HrSystem.Application.Approvals;

/// <param name="IsApprover">Whether the signed-in user decides on anybody's requests (the approvals page is shown).</param>
/// <param name="PendingTimesheets">Timesheets waiting for their decision.</param>
public sealed record ApprovalSummaryDto(bool IsApprover, int PendingTimesheets);

/// <summary>What waits for the signed-in user's decision, across modules.</summary>
public sealed class ApprovalService(IAppDbContext db, Approvers approvers)
{
    public async Task<ApprovalSummaryDto> GetSummaryAsync(CancellationToken cancellationToken)
    {
        var employeeIds = approvers.EmployeesApprovedByCurrentUser();
        var pendingTimesheets = await db.Timesheets.CountAsync(
            t => t.Status == TimesheetStatus.Submitted && employeeIds.Contains(t.EmployeeId), cancellationToken);

        // Someone who still has requests to decide on (e.g. of a former subordinate) is an approver too.
        var isApprover = pendingTimesheets > 0 || await approvers.CurrentUserIsApproverAsync(cancellationToken);

        return new ApprovalSummaryDto(isApprover, pendingTimesheets);
    }
}

export const approvalsPath = '/approvals'

/** The page where an approver reviews a timesheet and decides on it. */
export const timesheetApprovalPath = (id: string) => `/approvals/timesheets/${id}`

/** The page where an approver reviews an absence request and decides on it. */
export const absenceApprovalPath = (id: string) => `/approvals/absences/${id}`

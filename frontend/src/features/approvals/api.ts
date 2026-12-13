import { useQuery } from '@tanstack/react-query'
import { api } from '../../api/client'

/** What waits for the signed-in user's decision. */
export interface ApprovalSummary {
  /**
   * Whether the user decides on anybody's requests: someone's manager in the organization
   * structure, or HR. Not tied to the Manager role.
   */
  isApprover: boolean
  pendingTimesheets: number
}

export const approvalKeys = {
  all: ['approvals'] as const,
  summary: ['approvals', 'summary'] as const,
}

export const approvalsApi = {
  getSummary: () => api.get<ApprovalSummary>('/api/approvals/summary'),
}

/** The summary for the menu and the dashboard; refreshed every minute, as requests come in from others. */
export function useApprovalSummary() {
  return useQuery({ queryKey: approvalKeys.summary, queryFn: approvalsApi.getSummary, refetchInterval: 60_000 })
}

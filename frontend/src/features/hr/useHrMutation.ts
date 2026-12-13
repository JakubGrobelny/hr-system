import { useNotifyingMutation } from '../../api/useNotifyingMutation'
import { absenceKeys } from '../absences/api'
import { approvalKeys } from '../approvals/api'
import { employeeKeys } from '../employees/api'
import { organizationKeys } from '../organization/api'
import { hrKeys } from './api'

/**
 * Mutation of organization data by HR. Any change can affect the directory, the org chart and
 * the team/position counters, so all of them are refreshed afterwards; so is leave, which
 * depends on the employment period and seniority, and approvals, which follow the managers.
 */
export function useHrMutation<TVariables, TData>(
  options: Omit<Parameters<typeof useNotifyingMutation<TVariables, TData>>[0], 'invalidates'>,
) {
  return useNotifyingMutation({
    ...options,
    invalidates: [
      hrKeys.employees,
      employeeKeys.all,
      organizationKeys.teams,
      organizationKeys.positions,
      absenceKeys.all,
      approvalKeys.all,
    ],
  })
}

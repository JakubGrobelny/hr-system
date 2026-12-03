import { useNotifyingMutation } from '../../api/useNotifyingMutation'
import { employeeKeys } from '../employees/api'
import { organizationKeys } from '../organization/api'
import { hrKeys } from './api'

/**
 * Mutation of organization data by HR. Any change can affect the directory, the org chart and
 * the team/position counters, so all of them are refreshed afterwards.
 */
export function useHrMutation<TVariables, TData>(
  options: Omit<Parameters<typeof useNotifyingMutation<TVariables, TData>>[0], 'invalidates'>,
) {
  return useNotifyingMutation({
    ...options,
    invalidates: [hrKeys.employees, employeeKeys.all, organizationKeys.teams, organizationKeys.positions],
  })
}

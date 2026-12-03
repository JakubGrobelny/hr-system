import { notifications } from '@mantine/notifications'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { getErrorMessage } from '../../api/client'
import { employeeKeys } from '../employees/api'
import { organizationKeys } from '../organization/api'
import { hrKeys } from './api'

interface HrMutationOptions<TVariables, TData> {
  mutationFn: (variables: TVariables) => Promise<TData>
  successMessage: string
  onSuccess?: () => void
  /** Show failures as a notification; forms show them inline instead. */
  notifyOnError?: boolean
}

/**
 * Mutation of organization data by HR. Any change can affect the directory, the org chart and
 * the team/position counters, so all of them are refreshed afterwards.
 */
export function useHrMutation<TVariables, TData>({
  mutationFn,
  successMessage,
  onSuccess,
  notifyOnError = false,
}: HrMutationOptions<TVariables, TData>) {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn,
    onSuccess: async () => {
      await Promise.all(
        [hrKeys.employees, employeeKeys.all, organizationKeys.teams, organizationKeys.positions].map((queryKey) =>
          queryClient.invalidateQueries({ queryKey }),
        ),
      )
      notifications.show({ color: 'green', message: successMessage })
      onSuccess?.()
    },
    onError: (error) => {
      if (notifyOnError) {
        notifications.show({ color: 'red', title: 'Operacja nie powiodła się', message: getErrorMessage(error) })
      }
    },
  })
}

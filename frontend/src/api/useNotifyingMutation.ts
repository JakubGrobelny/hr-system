import { notifications } from '@mantine/notifications'
import { useMutation, useQueryClient, type QueryKey } from '@tanstack/react-query'
import { getErrorMessage } from './client'

interface NotifyingMutationOptions<TVariables, TData> {
  mutationFn: (variables: TVariables) => Promise<TData>
  /** Queries showing data the mutation changes; they are refreshed after it succeeds. */
  invalidates: readonly QueryKey[]
  successMessage: string
  onSuccess?: (data: TData) => void
  /** Show failures as a notification; forms show them inline instead. */
  notifyOnError?: boolean
}

/** A mutation that refreshes the affected queries and reports the outcome with a notification. */
export function useNotifyingMutation<TVariables, TData>({
  mutationFn,
  invalidates,
  successMessage,
  onSuccess,
  notifyOnError = false,
}: NotifyingMutationOptions<TVariables, TData>) {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn,
    onSuccess: async (data) => {
      await Promise.all(invalidates.map((queryKey) => queryClient.invalidateQueries({ queryKey })))
      notifications.show({ color: 'green', message: successMessage })
      onSuccess?.(data)
    },
    onError: (error) => {
      if (notifyOnError) {
        notifications.show({ color: 'red', title: 'Operacja nie powiodła się', message: getErrorMessage(error) })
      }
    },
  })
}

import { Button, Group, Modal, Text } from '@mantine/core'
import type { ReactNode } from 'react'

interface ConfirmDialogProps {
  opened: boolean
  title: string
  children: ReactNode
  confirmLabel?: string
  /** Color of the confirm button: red for destructive actions (the default). */
  confirmColor?: string
  loading?: boolean
  onConfirm: () => void
  onClose: () => void
}

/** Asks the user to confirm an action with lasting effects, e.g. deleting something. */
export function ConfirmDialog({
  opened,
  title,
  children,
  confirmLabel = 'Usuń',
  confirmColor = 'red',
  loading,
  onConfirm,
  onClose,
}: ConfirmDialogProps) {
  return (
    <Modal opened={opened} onClose={onClose} title={title} centered>
      <Text size="sm">{children}</Text>
      <Group justify="flex-end" mt="lg">
        <Button variant="default" onClick={onClose}>
          Anuluj
        </Button>
        <Button color={confirmColor} loading={loading} onClick={onConfirm}>
          {confirmLabel}
        </Button>
      </Group>
    </Modal>
  )
}

import { Alert, Button, Group, Modal, Stack, Textarea } from '@mantine/core'
import { useState, type FormEvent } from 'react'
import { getErrorMessage } from '../../api/client'

const commentMaxLength = 1000

interface RejectModalProps {
  opened: boolean
  /** E.g. "Odrzucić timesheet?" */
  title: string
  /** What the comment is for and who sees it. */
  description: string
  loading: boolean
  error: Error | null
  onSubmit: (comment: string) => void
  onClose: () => void
}

/** Asks the approver why they reject a request; the reason is required. */
export function RejectModal({ opened, title, description, loading, error, onSubmit, onClose }: RejectModalProps) {
  const [comment, setComment] = useState('')

  const submit = (event: FormEvent) => {
    event.preventDefault()
    if (comment.trim()) onSubmit(comment.trim())
  }

  return (
    <Modal opened={opened} onClose={onClose} title={title} centered>
      <form onSubmit={submit}>
        <Stack>
          <Textarea
            label="Komentarz"
            description={description}
            required
            autosize
            minRows={3}
            maxLength={commentMaxLength}
            value={comment}
            onChange={(event) => setComment(event.currentTarget.value)}
            data-autofocus
          />
          {error && <Alert color="red">{getErrorMessage(error)}</Alert>}
          <Group justify="flex-end">
            <Button variant="default" onClick={onClose}>
              Anuluj
            </Button>
            <Button type="submit" color="red" loading={loading} disabled={!comment.trim()}>
              Odrzuć
            </Button>
          </Group>
        </Stack>
      </form>
    </Modal>
  )
}

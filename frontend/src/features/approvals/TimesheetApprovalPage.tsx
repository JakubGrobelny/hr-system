import { Alert, Badge, Button, Card, Group, Modal, SimpleGrid, Stack, Text, Textarea, Title } from '@mantine/core'
import { IconArrowLeft, IconCheck, IconX } from '@tabler/icons-react'
import { useQuery } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import { getErrorMessage } from '../../api/client'
import { useNotifyingMutation } from '../../api/useNotifyingMutation'
import { ConfirmDialog } from '../../components/ConfirmDialog'
import { Field } from '../../components/Field'
import { formatTimestamp } from '../../format'
import { QueryState } from '../../pages/QueryState'
import { useCalendarDays } from '../calendar/api'
import { CalendarDayBadges } from '../calendar/CalendarDayBadges'
import { EmployeeLink } from '../organization/EmployeeTable'
import { timeTrackingApi, timeTrackingKeys, type TimesheetDetail } from '../timeTracking/api'
import { TimesheetHistory } from '../timeTracking/TimesheetHistory'
import { timesheetStatusColors, timesheetStatusLabels } from '../timeTracking/timesheetStatus'
import { addDays, formatDuration, formatWeekRange } from '../timeTracking/week'
import { WeekEntriesTable } from '../timeTracking/WeekEntriesTable'
import { approvalKeys } from './api'
import { approvalsPath } from './paths'

const commentMaxLength = 1000

/** A submitted timesheet with its entries, where the approver approves or rejects it. */
export function TimesheetApprovalPage() {
  const { id = '' } = useParams()
  const detail = useQuery({ queryKey: timeTrackingKeys.timesheet(id), queryFn: () => timeTrackingApi.getTimesheet(id) })

  return (
    <Stack>
      <Group>
        <Button component={Link} to={approvalsPath} variant="subtle" leftSection={<IconArrowLeft size={16} />} px={0}>
          Do zatwierdzenia
        </Button>
      </Group>
      <QueryState query={detail}>{(data) => <TimesheetReview detail={data} />}</QueryState>
    </Stack>
  )
}

function TimesheetReview({ detail }: { detail: TimesheetDetail }) {
  const { timesheet, entries, canDecide } = detail
  const id = timesheet.id ?? ''
  const navigate = useNavigate()
  const [approving, setApproving] = useState(false)
  const [rejecting, setRejecting] = useState(false)
  const calendar = useCalendarDays(timesheet.weekStart, addDays(timesheet.weekStart, 6))

  const invalidates = [timeTrackingKeys.all, approvalKeys.all]
  const backToList = () => navigate(approvalsPath)
  const approve = useNotifyingMutation<void, TimesheetDetail>({
    mutationFn: () => timeTrackingApi.approveTimesheet(id),
    invalidates,
    successMessage: 'Zatwierdzono timesheet.',
    onSuccess: backToList,
    notifyOnError: true,
  })
  const reject = useNotifyingMutation({
    mutationFn: (comment: string) => timeTrackingApi.rejectTimesheet(id, comment),
    invalidates,
    successMessage: 'Odrzucono timesheet.',
    onSuccess: backToList,
  })

  return (
    <>
      <Card withBorder radius="md">
        <Group justify="space-between" align="flex-start" mb="md">
          <div>
            <Group gap="xs">
              <Title order={2}>Timesheet: {timesheet.employee.name}</Title>
              {timesheet.status && (
                <Badge color={timesheetStatusColors[timesheet.status]} variant="light">
                  {timesheetStatusLabels[timesheet.status]}
                </Badge>
              )}
            </Group>
            <Text c="dimmed">Tydzień {formatWeekRange(timesheet.weekStart)}</Text>
          </div>
          {canDecide && (
            <Group gap="xs">
              <Button color="green" leftSection={<IconCheck size={16} />} onClick={() => setApproving(true)}>
                Zatwierdź
              </Button>
              <Button color="red" variant="light" leftSection={<IconX size={16} />} onClick={() => setRejecting(true)}>
                Odrzuć
              </Button>
            </Group>
          )}
        </Group>

        {timesheet.status === 'Rejected' && timesheet.decisionComment && (
          <Alert color="red" title="Powód odrzucenia" mb="md">
            <Text size="sm" style={{ whiteSpace: 'pre-wrap' }}>
              {timesheet.decisionComment}
            </Text>
          </Alert>
        )}

        <SimpleGrid cols={{ base: 1, sm: 3 }}>
          <Field label="Pracownik">
            <EmployeeLink employee={timesheet.employee} />
          </Field>
          <Field label="Suma godzin">
            <Text ff="monospace">{formatDuration(timesheet.totalSeconds)}</Text>
          </Field>
          <Field label="Wysłano">
            <Text>{formatTimestamp(timesheet.submittedAt)}</Text>
          </Field>
        </SimpleGrid>
      </Card>

      <Card withBorder radius="md" p={0}>
        <WeekEntriesTable
          monday={timesheet.weekStart}
          entries={entries}
          dayBadges={(day) => <CalendarDayBadges day={calendar.data?.get(day)} />}
        />
      </Card>

      <Card withBorder radius="md">
        <Title order={4} mb="md">
          Historia
        </Title>
        <TimesheetHistory history={timesheet.history} />
      </Card>

      <ConfirmDialog
        opened={approving}
        title="Zatwierdzić timesheet?"
        confirmLabel="Zatwierdź"
        confirmColor="green"
        loading={approve.isPending}
        onConfirm={() => approve.mutate()}
        onClose={() => setApproving(false)}
      >
        Pracownik: {timesheet.employee.name}, tydzień {formatWeekRange(timesheet.weekStart)}, suma:{' '}
        {formatDuration(timesheet.totalSeconds)}. Po zatwierdzeniu wpisów z tego tygodnia nie będzie można już zmieniać.
      </ConfirmDialog>

      <RejectModal
        opened={rejecting}
        loading={reject.isPending}
        error={reject.error}
        onSubmit={(comment) => reject.mutate(comment)}
        onClose={() => {
          setRejecting(false)
          reject.reset()
        }}
      />
    </>
  )
}

function RejectModal({
  opened,
  loading,
  error,
  onSubmit,
  onClose,
}: {
  opened: boolean
  loading: boolean
  error: Error | null
  onSubmit: (comment: string) => void
  onClose: () => void
}) {
  const [comment, setComment] = useState('')

  const submit = (event: FormEvent) => {
    event.preventDefault()
    if (comment.trim()) onSubmit(comment.trim())
  }

  return (
    <Modal opened={opened} onClose={onClose} title="Odrzucić timesheet?" centered>
      <form onSubmit={submit}>
        <Stack>
          <Textarea
            label="Komentarz"
            description="Napisz, co pracownik ma poprawić. Zobaczy komentarz przy swoim timesheecie."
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

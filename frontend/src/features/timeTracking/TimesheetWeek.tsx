import { ActionIcon, Alert, Badge, Box, Button, Card, Group, Popover, Text, ThemeIcon, Tooltip } from '@mantine/core'
import {
  IconChevronLeft,
  IconChevronRight,
  IconHistory,
  IconLock,
  IconPencil,
  IconPlayerPlay,
  IconPlus,
  IconSend,
  IconTrash,
} from '@tabler/icons-react'
import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { useSearchParams } from 'react-router'
import { useNotifyingMutation } from '../../api/useNotifyingMutation'
import { ConfirmDialog } from '../../components/ConfirmDialog'
import { formatDate, formatTimestamp } from '../../format'
import { QueryState } from '../../pages/QueryState'
import { useCalendarDays } from '../calendar/api'
import { CalendarDayBadges } from '../calendar/CalendarDayBadges'
import { timeTrackingApi, timeTrackingKeys, type TimeEntry, type Timesheet } from './api'
import { TimeEntryFormModal, type NewEntryDefaults } from './TimeEntryFormModal'
import { TimesheetHistory } from './TimesheetHistory'
import { isWeekLocked, submitAvailability, timesheetStatusColors, timesheetStatusLabels } from './timesheetStatus'
import {
  addDays,
  businessToday,
  formatDuration,
  formatWeekRange,
  isIsoDate,
  startOfWeek,
  suggestEntryTimes,
  sumDurations,
  timeRange,
  weekDays,
} from './week'
import { WeekEntriesTable } from './WeekEntriesTable'

type FormState = { entry: TimeEntry } | { defaults: NewEntryDefaults }

/**
 * The signed-in employee's entries of one week, Monday to Sunday, and the week's timesheet: its
 * status and submitting it for approval. The week lives in the URL.
 */
export function TimesheetWeek() {
  const [params, setParams] = useSearchParams()
  const today = businessToday()
  const currentMonday = startOfWeek(today)
  const weekParam = params.get('week')
  const monday = isIsoDate(weekParam) ? startOfWeek(weekParam) : currentMonday
  const sunday = addDays(monday, 6)

  const entries = useQuery({
    queryKey: timeTrackingKeys.entries(monday, sunday),
    queryFn: () => timeTrackingApi.getEntries(monday, sunday),
    placeholderData: keepPreviousData,
  })
  const timesheetQuery = useQuery({
    queryKey: timeTrackingKeys.timesheetWeek(monday),
    queryFn: () => timeTrackingApi.getTimesheetWeek(monday),
    placeholderData: keepPreviousData,
  })
  const projects = useQuery({ queryKey: timeTrackingKeys.projects, queryFn: timeTrackingApi.getProjects })
  const timer = useQuery({ queryKey: timeTrackingKeys.timer, queryFn: timeTrackingApi.getTimer })
  const calendar = useCalendarDays(monday, sunday)

  // The previous week's timesheet is kept while this one loads; its status must not be shown here.
  const timesheet = timesheetQuery.data?.weekStart === monday ? timesheetQuery.data : undefined
  const locked = isWeekLocked(timesheet?.status)
  const isDayClosed = (day: string) => calendar.data?.get(day)?.isPeriodClosed ?? false
  const closedDays = weekDays(monday).filter(isDayClosed).length

  const [form, setForm] = useState<FormState | null>(null)
  const [deleting, setDeleting] = useState<TimeEntry | null>(null)
  const [submitting, setSubmitting] = useState(false)

  const remove = useNotifyingMutation({
    mutationFn: (entry: TimeEntry) => timeTrackingApi.deleteEntry(entry.id),
    invalidates: [timeTrackingKeys.all],
    successMessage: 'Usunięto wpis.',
    onSuccess: () => setDeleting(null),
    notifyOnError: true,
  })
  const resume = useNotifyingMutation({
    mutationFn: (entry: TimeEntry) =>
      timeTrackingApi.startTimer({ projectId: entry.project.id, description: entry.description }),
    invalidates: [timeTrackingKeys.all],
    successMessage: 'Uruchomiono timer.',
    notifyOnError: true,
  })
  const submit = useNotifyingMutation({
    mutationFn: (week: string) => timeTrackingApi.submitTimesheet(week),
    invalidates: [timeTrackingKeys.all],
    successMessage: 'Wysłano timesheet do zatwierdzenia.',
    onSuccess: () => setSubmitting(false),
    notifyOnError: true,
  })

  const goToWeek = (week: string) =>
    setParams(
      (current) => {
        const next = new URLSearchParams(current)
        if (week === currentMonday) next.delete('week')
        else next.set('week', week)
        return next
      },
      { replace: true },
    )

  // Time can be registered again only in projects that still accept it.
  const canResume = (entry: TimeEntry) => projects.data?.some((project) => project.id === entry.project.id) ?? false

  const availability =
    timesheet && calendar.data
      ? submitAvailability({
          monday,
          currentMonday,
          status: timesheet.status,
          weekClosed: isDayClosed(monday) && isDayClosed(sunday),
          runningTimerDate: timer.data?.date ?? null,
        })
      : ({ kind: 'hidden' } as const)
  const weekTotal = entries.data ? sumDurations(entries.data) : 0

  const dayActions = (day: string, dayEntries: TimeEntry[]) =>
    !locked &&
    !isDayClosed(day) && (
      <Tooltip label="Dodaj wpis">
        <ActionIcon
          variant="subtle"
          aria-label={`Dodaj wpis: ${formatDate(day)}`}
          onClick={() =>
            setForm({
              defaults: {
                date: day,
                ...suggestEntryTimes(dayEntries.flatMap((entry) => (entry.endTime ? [entry.endTime] : []))),
              },
            })
          }
        >
          <IconPlus size={16} />
        </ActionIcon>
      </Tooltip>
    )

  const entryActions = (entry: TimeEntry) => {
    if (entry.isRunning) {
      return (
        <Badge color="green" variant="light">
          W toku
        </Badge>
      )
    }
    if (!entry.isEditable) {
      return (
        <Tooltip
          label={
            isDayClosed(entry.date)
              ? 'Okres rozliczeniowy jest zamknięty – wpis jest tylko do odczytu.'
              : locked
                ? 'Timesheet tego tygodnia został wysłany – wpis jest tylko do odczytu.'
                : 'Projekt jest zarchiwizowany – wpis jest tylko do odczytu.'
          }
        >
          <ThemeIcon variant="transparent" color="gray" size="sm">
            <IconLock size={16} />
          </ThemeIcon>
        </Tooltip>
      )
    }
    return (
      <>
        {canResume(entry) && (
          <Tooltip label="Kontynuuj (uruchom timer)">
            <ActionIcon
              variant="subtle"
              color="green"
              aria-label="Kontynuuj"
              loading={resume.isPending && resume.variables?.id === entry.id}
              onClick={() => resume.mutate(entry)}
            >
              <IconPlayerPlay size={16} />
            </ActionIcon>
          </Tooltip>
        )}
        <Tooltip label="Edytuj">
          <ActionIcon variant="subtle" aria-label="Edytuj" onClick={() => setForm({ entry })}>
            <IconPencil size={16} />
          </ActionIcon>
        </Tooltip>
        <Tooltip label="Usuń">
          <ActionIcon variant="subtle" color="red" aria-label="Usuń" onClick={() => setDeleting(entry)}>
            <IconTrash size={16} />
          </ActionIcon>
        </Tooltip>
      </>
    )
  }

  return (
    <Card withBorder radius="md" p={0}>
      <Group justify="space-between" p="md">
        <Group gap="xs">
          <ActionIcon variant="default" aria-label="Poprzedni tydzień" onClick={() => goToWeek(addDays(monday, -7))}>
            <IconChevronLeft size={16} />
          </ActionIcon>
          <Text fw={600} miw={180} ta="center">
            {formatWeekRange(monday)}
          </Text>
          <ActionIcon variant="default" aria-label="Następny tydzień" onClick={() => goToWeek(addDays(monday, 7))}>
            <IconChevronRight size={16} />
          </ActionIcon>
          {monday !== currentMonday && (
            <Button variant="subtle" size="xs" onClick={() => goToWeek(currentMonday)}>
              Bieżący tydzień
            </Button>
          )}
        </Group>

        <Group gap="sm">
          {entries.data && (
            <Text>
              Suma tygodnia: <b>{formatDuration(weekTotal)}</b>
            </Text>
          )}
          {timesheet?.status && (
            <Badge color={timesheetStatusColors[timesheet.status]} variant="light">
              {timesheetStatusLabels[timesheet.status]}
            </Badge>
          )}
          {timesheet && timesheet.history.length > 0 && (
            <Popover position="bottom-end" width={340} shadow="md" withinPortal>
              <Popover.Target>
                <Button variant="subtle" size="xs" leftSection={<IconHistory size={14} />}>
                  Historia
                </Button>
              </Popover.Target>
              <Popover.Dropdown>
                <TimesheetHistory history={timesheet.history} />
              </Popover.Dropdown>
            </Popover>
          )}
          {availability.kind === 'available' && (
            <Button leftSection={<IconSend size={16} />} onClick={() => setSubmitting(true)}>
              {availability.resubmit ? 'Wyślij ponownie' : 'Wyślij do zatwierdzenia'}
            </Button>
          )}
          {availability.kind === 'blocked' && (
            <Tooltip label={availability.reason}>
              <Button leftSection={<IconSend size={16} />} data-disabled onClick={(event) => event.preventDefault()}>
                Wyślij do zatwierdzenia
              </Button>
            </Tooltip>
          )}
        </Group>
      </Group>

      {timesheet && <TimesheetStatusAlert timesheet={timesheet} />}

      {closedDays > 0 && (
        <Box px="md" pb="md">
          <Alert color="gray" icon={<IconLock size={16} />}>
            {closedDays === 7
              ? 'Okres rozliczeniowy obejmujący ten tydzień został zamknięty. Wpisy są tylko do odczytu.'
              : 'Część tygodnia należy do zamkniętego okresu rozliczeniowego. Wpisów z tych dni nie można zmieniać.'}
          </Alert>
        </Box>
      )}

      <QueryState query={entries}>
        {(data) => (
          <WeekEntriesTable
            monday={monday}
            entries={data}
            today={today}
            dayBadges={(day) => <CalendarDayBadges day={calendar.data?.get(day)} />}
            dayActions={dayActions}
            entryActions={entryActions}
          />
        )}
      </QueryState>

      <TimeEntryFormModal
        opened={form !== null}
        onClose={() => setForm(null)}
        entry={form && 'entry' in form ? form.entry : undefined}
        defaults={form && 'defaults' in form ? form.defaults : undefined}
      />

      <ConfirmDialog
        opened={deleting !== null}
        title="Usunąć wpis?"
        loading={remove.isPending}
        onConfirm={() => deleting && remove.mutate(deleting)}
        onClose={() => setDeleting(null)}
      >
        {deleting &&
          `Wpis „${deleting.description}” z ${formatDate(deleting.date)} (${timeRange(deleting)}) zostanie usunięty.`}
      </ConfirmDialog>

      <ConfirmDialog
        opened={submitting}
        title="Wysłać timesheet do zatwierdzenia?"
        confirmLabel="Wyślij"
        confirmColor="blue"
        loading={submit.isPending}
        onConfirm={() => submit.mutate(monday)}
        onClose={() => setSubmitting(false)}
      >
        Tydzień {formatWeekRange(monday)}, suma: {formatDuration(weekTotal)}. Do czasu decyzji przełożonego wpisów z tego
        tygodnia nie można zmieniać.
      </ConfirmDialog>
    </Card>
  )
}

function TimesheetStatusAlert({ timesheet }: { timesheet: Timesheet }) {
  const decision = timesheet.decidedBy && `${timesheet.decidedBy.name}, ${formatTimestamp(timesheet.decidedAt)}`

  switch (timesheet.status) {
    case 'Submitted':
      return (
        <Box px="md" pb="md">
          <Alert color="yellow">
            Timesheet czeka na zatwierdzenie (wysłany {formatTimestamp(timesheet.submittedAt)}). Do czasu decyzji wpisów
            z tego tygodnia nie można zmieniać.
          </Alert>
        </Box>
      )
    case 'Approved':
      return (
        <Box px="md" pb="md">
          <Alert color="green">
            Timesheet został zatwierdzony ({decision}). Wpisy z tego tygodnia są tylko do odczytu.
          </Alert>
        </Box>
      )
    case 'Rejected':
      return (
        <Box px="md" pb="md">
          <Alert color="red" title="Timesheet został odrzucony">
            <Text size="sm" style={{ whiteSpace: 'pre-wrap' }}>
              „{timesheet.decisionComment}”
            </Text>
            <Text size="xs" c="dimmed" mb="xs">
              {decision}
            </Text>
            <Text size="sm">Popraw wpisy i wyślij timesheet ponownie.</Text>
          </Alert>
        </Box>
      )
    default:
      return null
  }
}

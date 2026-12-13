import { ActionIcon, Badge, Button, Card, Group, Table, Text, ThemeIcon, Tooltip } from '@mantine/core'
import {
  IconChevronLeft,
  IconChevronRight,
  IconLock,
  IconPencil,
  IconPlayerPlay,
  IconPlus,
  IconTrash,
} from '@tabler/icons-react'
import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { Fragment, useState } from 'react'
import { useSearchParams } from 'react-router'
import { useNotifyingMutation } from '../../api/useNotifyingMutation'
import { ConfirmDialog } from '../../components/ConfirmDialog'
import { formatDate } from '../../format'
import { QueryState } from '../../pages/QueryState'
import { timeTrackingApi, timeTrackingKeys, type TimeEntry } from './api'
import { Elapsed } from './Elapsed'
import { TimeEntryFormModal, type NewEntryDefaults } from './TimeEntryFormModal'
import {
  addDays,
  businessToday,
  dayName,
  formatDuration,
  formatTime,
  formatWeekRange,
  isIsoDate,
  startOfWeek,
  suggestEntryTimes,
  weekDays,
} from './week'

type FormState = { entry: TimeEntry } | { defaults: NewEntryDefaults }

const sumDurations = (entries: readonly TimeEntry[]) =>
  entries.reduce((total, entry) => total + (entry.durationSeconds ?? 0), 0)

const timeRange = (entry: TimeEntry) =>
  `${formatTime(entry.startTime)}–${entry.endTime ? formatTime(entry.endTime, true) : '…'}`

/** The signed-in employee's entries of one week, Monday to Sunday. The week lives in the URL. */
export function TimesheetWeek() {
  const [params, setParams] = useSearchParams()
  const today = businessToday()
  const currentMonday = startOfWeek(today)
  const weekParam = params.get('week')
  const monday = isIsoDate(weekParam) ? startOfWeek(weekParam) : currentMonday
  const days = weekDays(monday)

  const entries = useQuery({
    queryKey: timeTrackingKeys.entries(monday, days[6]),
    queryFn: () => timeTrackingApi.getEntries(monday, days[6]),
    placeholderData: keepPreviousData,
  })
  const projects = useQuery({ queryKey: timeTrackingKeys.projects, queryFn: timeTrackingApi.getProjects })

  const [form, setForm] = useState<FormState | null>(null)
  const [deleting, setDeleting] = useState<TimeEntry | null>(null)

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
        {entries.data && (
          <Text>
            Suma tygodnia: <b>{formatDuration(sumDurations(entries.data))}</b>
          </Text>
        )}
      </Group>

      <QueryState query={entries}>
        {(data) => (
          <Table.ScrollContainer minWidth={760}>
            <Table verticalSpacing="xs">
              <Table.Thead>
                <Table.Tr>
                  <Table.Th w={120}>Godziny</Table.Th>
                  <Table.Th>Projekt</Table.Th>
                  <Table.Th>Opis</Table.Th>
                  <Table.Th w={90} ta="right">
                    Czas
                  </Table.Th>
                  <Table.Th w={120} />
                </Table.Tr>
              </Table.Thead>
              <Table.Tbody>
                {days.map((day) => {
                  const dayEntries = data.filter((entry) => entry.date === day)
                  const addEntry = () =>
                    setForm({
                      defaults: {
                        date: day,
                        ...suggestEntryTimes(dayEntries.flatMap((entry) => (entry.endTime ? [entry.endTime] : []))),
                      },
                    })
                  return (
                    <Fragment key={day}>
                      <Table.Tr bg="var(--mantine-color-default-hover)">
                        <Table.Td colSpan={3}>
                          <Group gap="xs">
                            <Text fw={600} size="sm">
                              {dayName(day)}, {formatDate(day)}
                            </Text>
                            {day === today && (
                              <Badge size="xs" variant="light">
                                Dziś
                              </Badge>
                            )}
                          </Group>
                        </Table.Td>
                        <Table.Td ta="right">
                          <Text fw={600} size="sm">
                            {formatDuration(sumDurations(dayEntries))}
                          </Text>
                        </Table.Td>
                        <Table.Td ta="right">
                          <Tooltip label="Dodaj wpis">
                            <ActionIcon variant="subtle" aria-label={`Dodaj wpis: ${formatDate(day)}`} onClick={addEntry}>
                              <IconPlus size={16} />
                            </ActionIcon>
                          </Tooltip>
                        </Table.Td>
                      </Table.Tr>
                      {dayEntries.map((entry) => (
                        <Table.Tr key={entry.id}>
                          <Table.Td>
                            <Text size="sm" ff="monospace">
                              {timeRange(entry)}
                            </Text>
                          </Table.Td>
                          <Table.Td>
                            <Text size="sm" fw={500}>
                              {entry.project.name}
                            </Text>
                            <Text size="xs" c="dimmed">
                              {entry.client.name}
                            </Text>
                          </Table.Td>
                          <Table.Td>
                            <Text size="sm">{entry.description}</Text>
                          </Table.Td>
                          <Table.Td ta="right">
                            {entry.isRunning ? (
                              <Elapsed startedAt={entry.startedAt} size="sm" c="green" />
                            ) : (
                              <Text size="sm" ff="monospace">
                                {formatDuration(entry.durationSeconds ?? 0)}
                              </Text>
                            )}
                          </Table.Td>
                          <Table.Td>
                            <Group gap={4} justify="flex-end" wrap="nowrap">
                              {entry.isRunning ? (
                                <Badge color="green" variant="light">
                                  W toku
                                </Badge>
                              ) : !entry.isEditable ? (
                                <Tooltip label="Projekt jest zarchiwizowany – wpis jest tylko do odczytu.">
                                  <ThemeIcon variant="transparent" color="gray" size="sm">
                                    <IconLock size={16} />
                                  </ThemeIcon>
                                </Tooltip>
                              ) : (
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
                                    <ActionIcon
                                      variant="subtle"
                                      color="red"
                                      aria-label="Usuń"
                                      onClick={() => setDeleting(entry)}
                                    >
                                      <IconTrash size={16} />
                                    </ActionIcon>
                                  </Tooltip>
                                </>
                              )}
                            </Group>
                          </Table.Td>
                        </Table.Tr>
                      ))}
                    </Fragment>
                  )
                })}
              </Table.Tbody>
            </Table>
          </Table.ScrollContainer>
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
    </Card>
  )
}

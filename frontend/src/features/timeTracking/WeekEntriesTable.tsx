import { Badge, Group, Table, Text } from '@mantine/core'
import { Fragment, type ReactNode } from 'react'
import { formatDate } from '../../format'
import type { TimeEntry } from './api'
import { Elapsed } from './Elapsed'
import { dayName, formatDuration, sumDurations, timeRange, weekDays } from './week'

interface WeekEntriesTableProps {
  monday: string
  entries: readonly TimeEntry[]
  /** The day marked "Dziś". */
  today?: string
  /** Badges next to a day's name, e.g. a public holiday. */
  dayBadges?: (day: string) => ReactNode
  /** Buttons in a day's header row, e.g. to add an entry. */
  dayActions?: (day: string, dayEntries: TimeEntry[]) => ReactNode
  /** Buttons of an entry's row; without them (and `dayActions`) the table is read-only. */
  entryActions?: (entry: TimeEntry) => ReactNode
}

/** A week's time entries grouped by day, Monday to Sunday, with the daily totals. */
export function WeekEntriesTable({ monday, entries, today, dayBadges, dayActions, entryActions }: WeekEntriesTableProps) {
  const hasActions = dayActions !== undefined || entryActions !== undefined

  return (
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
            {hasActions && <Table.Th w={120} />}
          </Table.Tr>
        </Table.Thead>
        <Table.Tbody>
          {weekDays(monday).map((day) => {
            const dayEntries = entries.filter((entry) => entry.date === day)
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
                      {dayBadges?.(day)}
                    </Group>
                  </Table.Td>
                  <Table.Td ta="right">
                    <Text fw={600} size="sm">
                      {formatDuration(sumDurations(dayEntries))}
                    </Text>
                  </Table.Td>
                  {hasActions && <Table.Td ta="right">{dayActions?.(day, dayEntries)}</Table.Td>}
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
                    {hasActions && (
                      <Table.Td>
                        <Group gap={4} justify="flex-end" wrap="nowrap">
                          {entryActions?.(entry)}
                        </Group>
                      </Table.Td>
                    )}
                  </Table.Tr>
                ))}
              </Fragment>
            )
          })}
        </Table.Tbody>
      </Table>
    </Table.ScrollContainer>
  )
}

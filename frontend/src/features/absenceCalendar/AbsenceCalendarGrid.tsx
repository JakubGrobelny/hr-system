import { Badge, Box, Group, Table, Text, Tooltip } from '@mantine/core'
import { Fragment, type CSSProperties } from 'react'
import { Link } from 'react-router'
import type { AbsenceCalendarEntry, AbsenceCalendarRow } from '../absences/api'
import type { CalendarDay } from '../calendar/api'
import { EmployeeLink } from '../organization/EmployeeTable'
import { absenceStyle, describeAbsence } from './absenceDisplay'
import { absenceLink, absenceOn, absentWorkingDays, groupByTeam, weekdayShort } from './calendarMonth'

interface AbsenceCalendarGridProps {
  /** The days of the month, yyyy-mm-dd. */
  days: readonly string[]
  rows: readonly AbsenceCalendarRow[]
  /** The company calendar of the month; weekends count as days off until it loads. */
  calendarDays: ReadonlyMap<string, CalendarDay> | undefined
  today: string
  /** Show a heading row for each team (the whole company is shown). */
  groupByTeams: boolean
  myEmployeeId: string | undefined
}

const nameWidth = 200
const dayWidth = 30
const totalWidth = 56

const stickyName: CSSProperties = {
  position: 'sticky',
  left: 0,
  zIndex: 1,
  width: nameWidth,
  background: 'var(--mantine-color-body)',
}

/** Employees in rows, the days of a month in columns, absences as bars. */
export function AbsenceCalendarGrid({
  days,
  rows,
  calendarDays,
  today,
  groupByTeams,
  myEmployeeId,
}: AbsenceCalendarGridProps) {
  const isWorkingDay = (day: string) =>
    calendarDays?.get(day)?.isWorkingDay ?? !['So', 'Nd'].includes(weekdayShort(day))
  const columnBackground = (day: string) =>
    day === today
      ? 'var(--mantine-color-blue-light)'
      : isWorkingDay(day)
        ? undefined
        : 'var(--mantine-color-gray-light)'
  const groups = groupByTeams ? groupByTeam(rows) : [{ team: null, rows: [...rows] }]

  return (
    <Table.ScrollContainer minWidth={nameWidth + days.length * dayWidth + totalWidth}>
      <Table layout="fixed" horizontalSpacing={0} verticalSpacing={4} withRowBorders>
        <Table.Thead>
          <Table.Tr>
            <Table.Th style={stickyName} pl="md">
              Pracownik
            </Table.Th>
            {days.map((day) => {
              const holiday = calendarDays?.get(day)?.holiday
              const header = (
                <Box ta="center">
                  <Text size="xs" fw={day === today ? 700 : 500} c={holiday ? 'red' : undefined}>
                    {Number(day.slice(8))}
                  </Text>
                  <Text fz={10} c="dimmed">
                    {weekdayShort(day)}
                  </Text>
                </Box>
              )
              return (
                <Table.Th key={day} w={dayWidth} p={0} style={{ background: columnBackground(day) }}>
                  {holiday ? <Tooltip label={holiday}>{header}</Tooltip> : header}
                </Table.Th>
              )
            })}
            <Table.Th w={totalWidth} ta="center">
              <Tooltip
                label="Dni robocze nieobecności w tym miesiącu, łącznie z widocznymi wnioskami czekającymi na decyzję"
                multiline
                w={240}
              >
                <Text size="xs" fw={700}>
                  Dni
                </Text>
              </Tooltip>
            </Table.Th>
          </Table.Tr>
        </Table.Thead>
        <Table.Tbody>
          {groups.map((group) => (
            <Fragment key={group.team?.id ?? 'none'}>
              {groupByTeams && (
                <Table.Tr bg="var(--mantine-color-default-hover)">
                  <Table.Td colSpan={days.length + 2} pl="md">
                    <Text size="sm" fw={600}>
                      {group.team?.name ?? 'Bez zespołu'}
                    </Text>
                  </Table.Td>
                </Table.Tr>
              )}
              {group.rows.map((row) => (
                <Table.Tr key={row.employee.id}>
                  <Table.Td style={stickyName} pl="md">
                    <Group gap={6} wrap="nowrap">
                      <Text size="sm" truncate>
                        <EmployeeLink employee={row.employee} />
                      </Text>
                      {row.employee.id === myEmployeeId && (
                        <Badge size="xs" variant="light">
                          Ty
                        </Badge>
                      )}
                    </Group>
                  </Table.Td>
                  {days.map((day) => {
                    const absence = absenceOn(row.absences, day)
                    return (
                      <Table.Td key={day} p={0} style={{ background: columnBackground(day) }}>
                        {absence && (
                          <AbsenceBar
                            absence={absence}
                            day={day}
                            isWorkingDay={isWorkingDay(day)}
                            link={absenceLink(row, absence, myEmployeeId)}
                          />
                        )}
                      </Table.Td>
                    )
                  })}
                  <Table.Td ta="center">
                    <Text size="sm" c={row.absences.length === 0 ? 'dimmed' : undefined}>
                      {absentWorkingDays(row.absences, days, isWorkingDay)}
                    </Text>
                  </Table.Td>
                </Table.Tr>
              ))}
            </Fragment>
          ))}
        </Table.Tbody>
      </Table>
    </Table.ScrollContainer>
  )
}

/** One day of an absence: rounded where it starts and ends, so the days of a period join into a bar. */
function AbsenceBar({
  absence,
  day,
  isWorkingDay,
  link,
}: {
  absence: AbsenceCalendarEntry
  day: string
  isWorkingDay: boolean
  link: string | null
}) {
  const starts = absence.startDate === day
  const ends = absence.endDate === day
  const label = describeAbsence(absence)
  const style: CSSProperties = {
    ...absenceStyle(absence.type, absence.status),
    display: 'block',
    height: 20,
    marginLeft: starts ? 2 : 0,
    marginRight: ends ? 2 : 0,
    borderRadius: `${starts ? 4 : 0}px ${ends ? 4 : 0}px ${ends ? 4 : 0}px ${starts ? 4 : 0}px`,
    borderLeftWidth: starts ? 1 : 0,
    borderRightWidth: ends ? 1 : 0,
    // Days off within the period are part of it, but no working time is missed on them.
    opacity: isWorkingDay ? 1 : 0.5,
  }

  return (
    <Tooltip label={link ? `${label} – kliknij, aby otworzyć wniosek` : label} openDelay={100}>
      {link ? <Box component={Link} to={link} aria-label={label} style={style} /> : <Box aria-label={label} style={style} />}
    </Tooltip>
  )
}

import { ActionIcon, Box, Button, Card, Group, Select, Stack, Switch, Text, Title } from '@mantine/core'
import { IconChevronLeft, IconChevronRight } from '@tabler/icons-react'
import { keepPreviousData, useQuery } from '@tanstack/react-query'
import type { CSSProperties } from 'react'
import { useSearchParams } from 'react-router'
import { useAuth } from '../../auth/AuthContext'
import { QueryState } from '../../pages/QueryState'
import { absenceTypeLabels, absenceTypes } from '../absences/absenceTypes'
import { absenceKeys, absencesApi } from '../absences/api'
import { useCalendarDays } from '../calendar/api'
import { employeeKeys, employeesApi } from '../employees/api'
import { organizationApi, organizationKeys } from '../organization/api'
import { businessToday } from '../timeTracking/week'
import { absenceStyle } from './absenceDisplay'
import { AbsenceCalendarGrid } from './AbsenceCalendarGrid'
import { addMonths, formatMonth, isMonth, monthDays, monthOf } from './calendarMonth'

/** The `team` parameter for the whole company. */
const everyone = 'all'
const isGuid = (value: string) => /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(value)

/**
 * Who is away when, a month at a time: the employees of a team (by default the signed-in user's)
 * or of the whole company. The month, the team and the filter live in the URL.
 */
export function AbsenceCalendarPage() {
  const { user } = useAuth()
  const [params, setParams] = useSearchParams()
  const today = businessToday()
  const currentMonth = monthOf(today)
  const monthParam = params.get('month')
  const month = isMonth(monthParam) ? monthParam : currentMonth
  const teamParam = params.get('team')
  const chosenTeam = teamParam === everyone || (teamParam !== null && isGuid(teamParam)) ? teamParam : null
  const onlyAbsent = params.get('absent') === '1'

  const profile = useQuery({ queryKey: employeeKeys.me, queryFn: employeesApi.getMe })
  const teams = useQuery({ queryKey: organizationKeys.teams, queryFn: organizationApi.getTeams })
  // Without a choice in the URL, the signed-in user's team, or everyone when they have none.
  const defaultTeam = profile.data?.team?.id ?? everyone
  const team = chosenTeam ?? (profile.isFetched ? defaultTeam : null)
  const teamId = team === everyone ? null : team

  const days = monthDays(month)
  const [from, to] = [days[0], days[days.length - 1]]
  const calendar = useQuery({
    queryKey: absenceKeys.calendar(from, to, teamId),
    queryFn: () => absencesApi.getCalendar(from, to, teamId),
    enabled: team !== null,
    placeholderData: keepPreviousData,
  })
  const calendarDays = useCalendarDays(from, to)

  const setParam = (name: string, value: string | null) =>
    setParams(
      (current) => {
        const next = new URLSearchParams(current)
        if (value === null) next.delete(name)
        else next.set(name, value)
        return next
      },
      { replace: true },
    )
  const goToMonth = (next: string) => setParam('month', next === currentMonth ? null : next)

  const teamOptions = [
    { value: everyone, label: 'Cała firma' },
    ...[...(teams.data ?? [])]
      .sort((a, b) => a.name.localeCompare(b.name, 'pl'))
      .map((t) => ({ value: t.id, label: t.name })),
  ]

  return (
    <Stack>
      <div>
        <Title order={2}>Kalendarz nieobecności</Title>
        <Text c="dimmed" size="sm">
          Wnioski czekające na decyzję i rodzaj nieobecności widzą tylko pracownik, osoby decydujące o jego wnioskach
          i dział HR. Pozostali widzą jedynie zatwierdzone nieobecności, bez ich rodzaju.
        </Text>
      </div>

      <Group justify="space-between">
        <Group gap="xs">
          <ActionIcon variant="default" aria-label="Poprzedni miesiąc" onClick={() => goToMonth(addMonths(month, -1))}>
            <IconChevronLeft size={16} />
          </ActionIcon>
          <Text fw={600} miw={150} ta="center">
            {formatMonth(month)}
          </Text>
          <ActionIcon variant="default" aria-label="Następny miesiąc" onClick={() => goToMonth(addMonths(month, 1))}>
            <IconChevronRight size={16} />
          </ActionIcon>
          {month !== currentMonth && (
            <Button variant="subtle" size="xs" onClick={() => goToMonth(currentMonth)}>
              Bieżący miesiąc
            </Button>
          )}
        </Group>
        <Group gap="md">
          <Switch
            label="Tylko nieobecni"
            checked={onlyAbsent}
            onChange={(event) => setParam('absent', event.currentTarget.checked ? '1' : null)}
          />
          <Select
            aria-label="Zespół"
            data={teamOptions}
            value={team}
            onChange={(value) => value && setParam('team', value === defaultTeam ? null : value)}
            allowDeselect={false}
            searchable
            w={240}
          />
        </Group>
      </Group>

      <Card withBorder radius="md" p={0}>
        <QueryState query={calendar}>
          {(data) => {
            const rows = onlyAbsent ? data.employees.filter((row) => row.absences.length > 0) : data.employees
            if (rows.length === 0) {
              return (
                <Text c="dimmed" p="md">
                  {data.employees.length === 0
                    ? 'Nikt nie był zatrudniony w tym zespole w tym miesiącu.'
                    : 'Nikt nie ma nieobecności w tym miesiącu.'}
                </Text>
              )
            }
            return (
              <AbsenceCalendarGrid
                days={days}
                rows={rows}
                calendarDays={calendarDays.data}
                today={today}
                groupByTeams={teamId === null}
                myEmployeeId={user?.employeeId}
              />
            )
          }}
        </QueryState>
      </Card>

      <Legend />
    </Stack>
  )
}

function Legend() {
  return (
    <Group gap="md">
      {absenceTypes.map((type) => (
        <LegendItem key={type} style={absenceStyle(type, 'Approved')} label={absenceTypeLabels[type]} />
      ))}
      <LegendItem style={absenceStyle(null, 'Approved')} label="Nieobecność (rodzaj niewidoczny)" />
      <LegendItem style={absenceStyle('AnnualLeave', 'Pending')} label="Wniosek czeka na decyzję" />
      <LegendItem style={{ background: 'var(--mantine-color-gray-light)' }} label="Weekend lub święto" />
    </Group>
  )
}

function LegendItem({ style, label }: { style: CSSProperties; label: string }) {
  return (
    <Group gap={6} wrap="nowrap">
      <Box w={18} h={12} style={{ ...style, borderRadius: 3 }} />
      <Text size="xs">{label}</Text>
    </Group>
  )
}

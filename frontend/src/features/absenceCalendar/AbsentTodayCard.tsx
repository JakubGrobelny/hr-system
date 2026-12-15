import { Anchor, Card, Group, Title } from '@mantine/core'
import { useQuery } from '@tanstack/react-query'
import { Link } from 'react-router'
import { QueryState } from '../../pages/QueryState'
import { absenceKeys, absencesApi } from '../absences/api'
import { employeeKeys, employeesApi } from '../employees/api'
import { businessToday } from '../timeTracking/week'
import { AbsenceList } from './AbsenceList'
import { listAbsences } from './calendarMonth'
import { absenceCalendarPath } from './paths'

/** Who of the signed-in user's team, or of the company when they have none, is away today. */
export function AbsentTodayCard() {
  const today = businessToday()
  const profile = useQuery({ queryKey: employeeKeys.me, queryFn: employeesApi.getMe })
  const team = profile.data?.team ?? null
  const teamId = team?.id ?? null
  const calendar = useQuery({
    queryKey: absenceKeys.calendar(today, today, teamId),
    queryFn: () => absencesApi.getCalendar(today, today, teamId),
    enabled: profile.isSuccess,
  })

  return (
    <Card withBorder radius="md">
      <Group justify="space-between" mb="sm" wrap="nowrap">
        <Title order={4}>{team ? `Nieobecni dziś: ${team.name}` : 'Nieobecni dziś'}</Title>
        <Anchor component={Link} to={absenceCalendarPath} size="sm" style={{ whiteSpace: 'nowrap' }}>
          Kalendarz nieobecności
        </Anchor>
      </Group>
      <QueryState query={calendar}>
        {(data) => (
          <AbsenceList
            items={listAbsences(data.employees)}
            emptyText={team ? 'Cały zespół jest dziś w pracy.' : 'Nikt nie jest dziś nieobecny.'}
          />
        )}
      </QueryState>
    </Card>
  )
}

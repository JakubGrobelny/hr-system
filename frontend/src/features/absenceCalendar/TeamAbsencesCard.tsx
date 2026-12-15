import { Anchor, Card, Group, Text, Title } from '@mantine/core'
import { useQuery } from '@tanstack/react-query'
import { Link } from 'react-router'
import { QueryState } from '../../pages/QueryState'
import { absenceKeys, absencesApi } from '../absences/api'
import { employeeKeys, employeesApi, type EntityRef } from '../employees/api'
import { AbsenceList } from './AbsenceList'
import { listAbsences, monthOf } from './calendarMonth'
import { teamMonthPath } from './paths'

interface TeamAbsencesCardProps {
  employee: EntityRef
  startDate: string
  endDate: string
}

/**
 * Who else of the employee's team is away during the period, e.g. for an approver deciding on the
 * employee's request.
 */
export function TeamAbsencesCard({ employee, startDate, endDate }: TeamAbsencesCardProps) {
  const profile = useQuery({ queryKey: employeeKeys.detail(employee.id), queryFn: () => employeesApi.getById(employee.id) })
  const team = profile.data?.team ?? null
  const calendar = useQuery({
    queryKey: absenceKeys.calendar(startDate, endDate, team?.id ?? null),
    queryFn: () => absencesApi.getCalendar(startDate, endDate, team?.id ?? null),
    enabled: team !== null,
  })

  if (!profile.isSuccess) return null
  if (team === null) {
    return (
      <Card withBorder radius="md">
        <Text size="sm" c="dimmed">
          Pracownik nie należy do żadnego zespołu, więc nie ma z kim porównać terminu.
        </Text>
      </Card>
    )
  }

  return (
    <Card withBorder radius="md">
      <Group justify="space-between" mb="sm" wrap="nowrap">
        <Title order={4}>Inne nieobecności w zespole {team.name} w tym czasie</Title>
        <Anchor component={Link} to={teamMonthPath(team.id, monthOf(startDate))} size="sm" style={{ whiteSpace: 'nowrap' }}>
          Kalendarz zespołu
        </Anchor>
      </Group>
      <QueryState query={calendar}>
        {(data) => (
          <AbsenceList
            items={listAbsences(data.employees.filter((row) => row.employee.id !== employee.id))}
            emptyText="Nikt inny z zespołu nie ma w tym czasie zaplanowanej nieobecności."
          />
        )}
      </QueryState>
    </Card>
  )
}

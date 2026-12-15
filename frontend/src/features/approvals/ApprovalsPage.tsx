import { Alert, Button, Card, Stack, Table, Text, Title } from '@mantine/core'
import { useQuery } from '@tanstack/react-query'
import { Link } from 'react-router'
import { formatDateRange, formatTimestamp } from '../../format'
import { QueryState } from '../../pages/QueryState'
import { absenceTypeLabels, formatHours, formatLeave } from '../absences/absenceTypes'
import { absenceKeys, absencesApi } from '../absences/api'
import { DeputiesCard } from '../deputies/DeputiesCard'
import { EmployeeLink } from '../organization/EmployeeTable'
import { timeTrackingApi, timeTrackingKeys } from '../timeTracking/api'
import { formatDuration, formatWeekRange } from '../timeTracking/week'
import { useApprovalSummary } from './api'
import { absenceApprovalPath, timesheetApprovalPath } from './paths'

/** Requests waiting for the signed-in user's decision, and the user's deputies. */
export function ApprovalsPage() {
  const summary = useApprovalSummary()
  const pending = useQuery({
    queryKey: timeTrackingKeys.pendingTimesheets,
    queryFn: timeTrackingApi.getPendingTimesheets,
    refetchInterval: 60_000,
  })
  const pendingAbsences = useQuery({
    queryKey: absenceKeys.pending,
    queryFn: absencesApi.getPending,
    refetchInterval: 60_000,
  })

  return (
    <Stack>
      <div>
        <Title order={2}>Do zatwierdzenia</Title>
        <Text c="dimmed" size="sm">
          Decyzje należą do bezpośredniego przełożonego pracownika, a w czasie zastępstwa także do jego zastępcy. Wnioski
          osób bez przełożonego rozpatruje dział HR. Pozostały urlop uwzględnia już dni z wniosku.
        </Text>
      </div>

      {summary.data?.isApprover === false && (
        <Alert color="gray">
          Nie zatwierdzasz teraz wniosków innych osób – nikt nie podlega Ci w strukturze organizacyjnej i nikogo dziś
          nie zastępujesz.
        </Alert>
      )}

      <Card withBorder radius="md" p={0}>
        <Title order={4} p="md">
          Timesheety
        </Title>
        <QueryState query={pending}>
          {(timesheets) =>
            timesheets.length === 0 ? (
              <Text c="dimmed" size="sm" px="md" pb="md">
                Brak timesheetów oczekujących na decyzję.
              </Text>
            ) : (
              <Table.ScrollContainer minWidth={640}>
                <Table verticalSpacing="sm" highlightOnHover>
                  <Table.Thead>
                    <Table.Tr>
                      <Table.Th>Pracownik</Table.Th>
                      <Table.Th>Tydzień</Table.Th>
                      <Table.Th ta="right">Suma</Table.Th>
                      <Table.Th>Wysłano</Table.Th>
                      <Table.Th />
                    </Table.Tr>
                  </Table.Thead>
                  <Table.Tbody>
                    {timesheets.map((timesheet) => (
                      <Table.Tr key={timesheet.id}>
                        <Table.Td>
                          <EmployeeLink employee={timesheet.employee} />
                        </Table.Td>
                        <Table.Td>{formatWeekRange(timesheet.weekStart)}</Table.Td>
                        <Table.Td ta="right" ff="monospace">
                          {formatDuration(timesheet.totalSeconds)}
                        </Table.Td>
                        <Table.Td>{formatTimestamp(timesheet.submittedAt)}</Table.Td>
                        <Table.Td ta="right">
                          <Button component={Link} to={timesheetApprovalPath(timesheet.id)} variant="light" size="xs">
                            Sprawdź
                          </Button>
                        </Table.Td>
                      </Table.Tr>
                    ))}
                  </Table.Tbody>
                </Table>
              </Table.ScrollContainer>
            )
          }
        </QueryState>
      </Card>

      <Card withBorder radius="md" p={0}>
        <Title order={4} p="md">
          Wnioski o nieobecność
        </Title>
        <QueryState query={pendingAbsences}>
          {(requests) =>
            requests.length === 0 ? (
              <Text c="dimmed" size="sm" px="md" pb="md">
                Brak wniosków o nieobecność oczekujących na decyzję.
              </Text>
            ) : (
              <Table.ScrollContainer minWidth={760}>
                <Table verticalSpacing="sm" highlightOnHover>
                  <Table.Thead>
                    <Table.Tr>
                      <Table.Th>Pracownik</Table.Th>
                      <Table.Th>Rodzaj</Table.Th>
                      <Table.Th>Termin</Table.Th>
                      <Table.Th ta="right">Dni robocze</Table.Th>
                      <Table.Th ta="right">Pozostały urlop</Table.Th>
                      <Table.Th>Złożono</Table.Th>
                      <Table.Th />
                    </Table.Tr>
                  </Table.Thead>
                  <Table.Tbody>
                    {requests.map((request) => (
                      <Table.Tr key={request.id}>
                        <Table.Td>
                          <EmployeeLink employee={request.employee} />
                        </Table.Td>
                        <Table.Td>{absenceTypeLabels[request.type]}</Table.Td>
                        <Table.Td>{formatDateRange(request.startDate, request.endDate)}</Table.Td>
                        <Table.Td ta="right">
                          {request.workingDays}
                          <Text size="xs" c="dimmed">
                            {formatHours(request.workingMinutes)}
                          </Text>
                        </Table.Td>
                        <Table.Td ta="right" c={(request.remainingMinutes ?? 0) < 0 ? 'red' : undefined}>
                          {request.remainingMinutes === null
                            ? '—'
                            : formatLeave(request.remainingMinutes, request.dailyMinutes)}
                        </Table.Td>
                        <Table.Td>{formatTimestamp(request.createdAt)}</Table.Td>
                        <Table.Td ta="right">
                          <Button component={Link} to={absenceApprovalPath(request.id)} variant="light" size="xs">
                            Sprawdź
                          </Button>
                        </Table.Td>
                      </Table.Tr>
                    ))}
                  </Table.Tbody>
                </Table>
              </Table.ScrollContainer>
            )
          }
        </QueryState>
      </Card>

      <DeputiesCard />
    </Stack>
  )
}

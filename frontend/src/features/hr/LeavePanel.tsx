import { Alert, Button, Card, Group, NumberInput, Select, Stack, Table, Text, TextInput, Title } from '@mantine/core'
import { useForm } from '@mantine/form'
import { IconPlus } from '@tabler/icons-react'
import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { getErrorMessage } from '../../api/client'
import { useNotifyingMutation } from '../../api/useNotifyingMutation'
import { YearSwitcher } from '../../components/YearSwitcher'
import { formatTimestamp } from '../../format'
import { QueryState } from '../../pages/QueryState'
import { AbsenceRequestTable } from '../absences/AbsenceRequestTable'
import { absenceKeys, absencesApi, type EmployeeLeave } from '../absences/api'
import { LeaveBalanceCard } from '../absences/LeaveBalanceCard'
import { fullName } from '../employees/api'
import { businessToday } from '../timeTracking/week'
import { hrApi, hrKeys } from './api'

/** Server limits of a correction. */
const maxAdjustmentDays = 100
const reasonMaxLength = 500

/** An employee's leave in a year as HR manages it: the balance, corrections and all requests. */
export function LeavePanel() {
  const currentYear = Number(businessToday().slice(0, 4))
  const [year, setYear] = useState(currentYear)
  const [employeeId, setEmployeeId] = useState<string | null>(null)
  const employees = useQuery({ queryKey: hrKeys.employees, queryFn: hrApi.getEmployees })

  const options = (employees.data ?? []).map((employee) => ({
    value: employee.id,
    label: employee.isActive ? fullName(employee) : `${fullName(employee)} (były pracownik)`,
  }))

  return (
    <Stack>
      <Group align="flex-end">
        <Select
          label="Pracownik"
          placeholder="Wybierz pracownika"
          data={options}
          searchable
          nothingFoundMessage="Nie znaleziono pracownika"
          value={employeeId}
          onChange={setEmployeeId}
          w={320}
        />
        <YearSwitcher year={year} currentYear={currentYear} onChange={setYear} />
      </Group>

      {employeeId ? (
        <EmployeeLeaveView employeeId={employeeId} year={year} />
      ) : (
        <Text c="dimmed" size="sm">
          Wybierz pracownika, aby zobaczyć jego urlop, korekty i wnioski o nieobecność.
        </Text>
      )}
    </Stack>
  )
}

function EmployeeLeaveView({ employeeId, year }: { employeeId: string; year: number }) {
  const leave = useQuery({
    queryKey: absenceKeys.employeeLeave(employeeId, year),
    queryFn: () => absencesApi.getEmployeeLeave(employeeId, year),
    placeholderData: keepPreviousData,
  })

  return (
    <QueryState query={leave}>
      {(data) => (
        <Stack style={{ opacity: leave.isPlaceholderData ? 0.6 : 1 }}>
          <LeaveBalanceCard
            balance={data.balance}
            title={`Urlop wypoczynkowy ${data.balance.year}: ${data.employee.name}`}
          />
          {/* Keyed, so a half-filled correction does not carry over to another employee or year. */}
          <AdjustmentsCard key={`${data.employee.id}:${data.balance.year}`} leave={data} />
          <Card withBorder radius="md" p={0}>
            <Title order={4} p="md">
              Wnioski o nieobecność
            </Title>
            <AbsenceRequestTable
              requests={data.requests}
              emptyText={`Brak wniosków o nieobecność rozpoczynającą się w ${data.balance.year} r.`}
            />
          </Card>
        </Stack>
      )}
    </QueryState>
  )
}

interface AdjustmentFormValues {
  days: number | string
  reason: string
}

/** HR's corrections of the year's leave; they cannot be changed or deleted, only offset by another. */
function AdjustmentsCard({ leave }: { leave: EmployeeLeave }) {
  const { employee, balance, adjustments } = leave
  const form = useForm<AdjustmentFormValues>({
    mode: 'controlled',
    initialValues: { days: '', reason: '' },
    validate: {
      days: (value) =>
        Number.isInteger(value) && value !== 0 && Math.abs(Number(value)) <= maxAdjustmentDays
          ? null
          : `Podaj liczbę dni od -${maxAdjustmentDays} do ${maxAdjustmentDays}, inną niż 0`,
      reason: (value) => (value.trim() ? null : 'Podaj powód korekty'),
    },
  })

  const add = useNotifyingMutation({
    mutationFn: (values: AdjustmentFormValues) =>
      absencesApi.addAdjustment(employee.id, balance.year, { days: Number(values.days), reason: values.reason.trim() }),
    invalidates: [absenceKeys.all],
    successMessage: 'Dodano korektę urlopu.',
    onSuccess: () => form.reset(),
  })

  return (
    <Card withBorder radius="md">
      <Title order={4}>Korekty urlopu {balance.year}</Title>
      <Text size="sm" c="dimmed" mb="md">
        Np. urlop zaległy z poprzedniego roku (liczba dodatnia) albo urlop wykorzystany u poprzedniego pracodawcy w tym
        roku (ujemna). Korekt nie można zmieniać ani usuwać: pomyłkę odwraca się korektą o przeciwnym znaku.
      </Text>

      {adjustments.length > 0 && (
        <Table.ScrollContainer minWidth={560} mb="md">
          <Table verticalSpacing="xs">
            <Table.Thead>
              <Table.Tr>
                <Table.Th ta="right">Dni</Table.Th>
                <Table.Th>Powód</Table.Th>
                <Table.Th>Dodał(a)</Table.Th>
              </Table.Tr>
            </Table.Thead>
            <Table.Tbody>
              {adjustments.map((adjustment) => (
                <Table.Tr key={adjustment.id}>
                  <Table.Td ta="right" c={adjustment.days < 0 ? 'red' : 'green'} fw={600}>
                    {adjustment.days > 0 ? `+${adjustment.days}` : adjustment.days}
                  </Table.Td>
                  <Table.Td style={{ whiteSpace: 'pre-wrap' }}>{adjustment.reason}</Table.Td>
                  <Table.Td>
                    <Text size="sm">{adjustment.createdBy.name}</Text>
                    <Text size="xs" c="dimmed">
                      {formatTimestamp(adjustment.createdAt)}
                    </Text>
                  </Table.Td>
                </Table.Tr>
              ))}
            </Table.Tbody>
          </Table>
        </Table.ScrollContainer>
      )}

      <form onSubmit={form.onSubmit((values) => add.mutate(values))}>
        <Stack gap="sm">
          {add.isError && <Alert color="red">{getErrorMessage(add.error)}</Alert>}
          <Group align="flex-start">
            <NumberInput
              label="Dni"
              required
              min={-maxAdjustmentDays}
              max={maxAdjustmentDays}
              allowDecimal={false}
              w={120}
              {...form.getInputProps('days')}
            />
            <TextInput
              label="Powód"
              required
              maxLength={reasonMaxLength}
              style={{ flex: 1 }}
              {...form.getInputProps('reason')}
            />
            <Button type="submit" leftSection={<IconPlus size={16} />} loading={add.isPending} mt={25}>
              Dodaj korektę
            </Button>
          </Group>
        </Stack>
      </form>
    </Card>
  )
}

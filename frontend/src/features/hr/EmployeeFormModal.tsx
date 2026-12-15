import { Alert, Button, Checkbox, Group, Modal, NumberInput, Select, SimpleGrid, Stack, TextInput } from '@mantine/core'
import { useForm } from '@mantine/form'
import { useQuery } from '@tanstack/react-query'
import { getErrorMessage } from '../../api/client'
import { todayIsoDate } from '../../format'
import { formatHours, formatWorkingTime, minutesPerFullDay } from '../absences/absenceTypes'
import { fullName } from '../employees/api'
import { organizationApi, organizationKeys } from '../organization/api'
import {
  hrApi,
  maxPriorSeniorityMonths,
  workingTimeFractions,
  type EmployeeRecord,
  type UpdateEmployeeRequest,
} from './api'
import { useHrMutation } from './useHrMutation'

interface EmployeeFormModalProps {
  opened: boolean
  onClose: () => void
  /** Employee to edit; a new profile is created when omitted. */
  employee?: EmployeeRecord
  /** All employees, used to choose the manager. */
  employees: EmployeeRecord[]
}

export function EmployeeFormModal({ opened, onClose, employee, employees }: EmployeeFormModalProps) {
  return (
    <Modal opened={opened} onClose={onClose} title={employee ? 'Edycja pracownika' : 'Nowy pracownik'} size="lg">
      {/* Keyed, so the form starts from the selected employee's data every time it opens. */}
      {opened && <EmployeeForm key={employee?.id ?? 'new'} employee={employee} employees={employees} onDone={onClose} />}
    </Modal>
  )
}

interface FormValues {
  firstName: string
  lastName: string
  email: string
  hireDate: string
  employmentEndDate: string
  teamId: string | null
  positionId: string | null
  managerId: string | null
  priorSeniorityMonths: number | string
  isFirstJob: boolean
  /** "3/4" */
  workingTime: string
}

const fractionValue = (numerator: number, denominator: number) => `${numerator}/${denominator}`

/** "3/4 etatu (6 h dziennie)" */
const fractionLabel = (numerator: number, denominator: number) =>
  `${formatWorkingTime(numerator, denominator)} (${formatHours((minutesPerFullDay * numerator) / denominator)} dziennie)`

/** The offered fractions, and the employee's own if it is not one of them. */
function workingTimeOptions(employee?: EmployeeRecord) {
  const fractions = [...workingTimeFractions]
  if (employee && !fractions.some(([n, d]) => n === employee.workingTimeNumerator && d === employee.workingTimeDenominator)) {
    fractions.push([employee.workingTimeNumerator, employee.workingTimeDenominator])
  }
  return fractions.map(([n, d]) => ({ value: fractionValue(n, d), label: fractionLabel(n, d) }))
}

function EmployeeForm({
  employee,
  employees,
  onDone,
}: {
  employee?: EmployeeRecord
  employees: EmployeeRecord[]
  onDone: () => void
}) {
  const isNew = !employee
  const teams = useQuery({ queryKey: organizationKeys.teams, queryFn: organizationApi.getTeams })
  const positions = useQuery({ queryKey: organizationKeys.positions, queryFn: organizationApi.getPositions })

  const form = useForm<FormValues>({
    mode: 'controlled',
    initialValues: {
      firstName: employee?.firstName ?? '',
      lastName: employee?.lastName ?? '',
      email: employee?.email ?? '',
      hireDate: employee?.hireDate ?? todayIsoDate(),
      employmentEndDate: employee?.employmentEndDate ?? '',
      teamId: employee?.team?.id ?? null,
      positionId: employee?.position?.id ?? null,
      managerId: employee?.manager?.id ?? null,
      priorSeniorityMonths: employee?.priorSeniorityMonths ?? 0,
      isFirstJob: employee?.isFirstJob ?? false,
      workingTime: employee ? fractionValue(employee.workingTimeNumerator, employee.workingTimeDenominator) : '1/1',
    },
    validate: {
      priorSeniorityMonths: (value) =>
        Number.isInteger(value) && Number(value) >= 0 && Number(value) <= maxPriorSeniorityMonths
          ? null
          : `Podaj liczbę miesięcy od 0 do ${maxPriorSeniorityMonths}`,
      firstName: (value) => (value.trim() ? null : 'Podaj imię'),
      lastName: (value) => (value.trim() ? null : 'Podaj nazwisko'),
      email: (value) => (!isNew || /^\S+@\S+\.\S+$/.test(value.trim()) ? null : 'Podaj poprawny adres e-mail'),
      hireDate: (value) => (value ? null : 'Podaj datę zatrudnienia'),
      employmentEndDate: (value, values) =>
        value && value < values.hireDate ? 'Data zakończenia nie może być wcześniejsza niż data zatrudnienia' : null,
    },
  })

  const save = useHrMutation({
    mutationFn: (values: FormValues) => {
      const [workingTimeNumerator, workingTimeDenominator] = values.workingTime.split('/').map(Number)
      const request: UpdateEmployeeRequest = {
        firstName: values.firstName.trim(),
        lastName: values.lastName.trim(),
        hireDate: values.hireDate,
        employmentEndDate: values.employmentEndDate || null,
        teamId: values.teamId,
        positionId: values.positionId,
        managerId: values.managerId,
        priorSeniorityMonths: Number(values.priorSeniorityMonths),
        isFirstJob: values.isFirstJob,
        workingTimeNumerator,
        workingTimeDenominator,
      }
      return employee
        ? hrApi.updateEmployee(employee.id, request)
        : hrApi.createEmployee({ ...request, email: values.email.trim() })
    },
    successMessage: isNew ? 'Dodano pracownika.' : 'Zapisano zmiany.',
    onSuccess: onDone,
  })

  // Current employees other than the edited one can be chosen as the manager. The current
  // manager stays selectable even if they have left, so the form does not silently change it.
  const managerOptions = employees
    .filter((e) => e.id !== employee?.id && (e.isActive || e.id === employee?.manager?.id))
    .map((e) => ({ value: e.id, label: e.position ? `${fullName(e)} (${e.position.name})` : fullName(e) }))

  return (
    <form onSubmit={form.onSubmit((values) => save.mutate(values))}>
      <Stack>
        {save.isError && <Alert color="red">{getErrorMessage(save.error)}</Alert>}

        <SimpleGrid cols={{ base: 1, sm: 2 }}>
          <TextInput label="Imię" required data-autofocus {...form.getInputProps('firstName')} />
          <TextInput label="Nazwisko" required {...form.getInputProps('lastName')} />
        </SimpleGrid>
        <TextInput
          label="E-mail służbowy"
          type="email"
          required={isNew}
          disabled={!isNew}
          description={isNew ? undefined : 'Adres e-mail jest loginem pracownika i nie można go zmienić.'}
          {...form.getInputProps('email')}
        />
        <SimpleGrid cols={{ base: 1, sm: 2 }}>
          <TextInput label="Data zatrudnienia" type="date" required {...form.getInputProps('hireDate')} />
          <TextInput
            label="Data zakończenia zatrudnienia"
            type="date"
            description="Pozostaw puste, jeśli zatrudnienie trwa."
            {...form.getInputProps('employmentEndDate')}
          />
        </SimpleGrid>
        <SimpleGrid cols={{ base: 1, sm: 2 }}>
          <Select
            label="Zespół"
            placeholder="Brak"
            data={teams.data?.map((team) => ({ value: team.id, label: team.name })) ?? []}
            searchable
            clearable
            {...form.getInputProps('teamId')}
          />
          <Select
            label="Stanowisko"
            placeholder="Brak"
            data={positions.data?.map((position) => ({ value: position.id, label: position.name })) ?? []}
            searchable
            clearable
            {...form.getInputProps('positionId')}
          />
        </SimpleGrid>
        <Select
          label="Bezpośredni przełożony"
          placeholder="Brak"
          description="Przełożony zatwierdza timesheety i wnioski o nieobecność pracownika."
          data={managerOptions}
          searchable
          clearable
          {...form.getInputProps('managerId')}
        />
        <SimpleGrid cols={{ base: 1, sm: 2 }}>
          <NumberInput
            label="Wcześniejszy staż pracy (miesiące)"
            description="Okresy pracy przed zatrudnieniem i nauki wliczane do stażu (art. 155 KP). Od 10 lat stażu urlop wynosi 26 dni."
            min={0}
            max={maxPriorSeniorityMonths}
            allowDecimal={false}
            allowNegative={false}
            {...form.getInputProps('priorSeniorityMonths')}
          />
          <Checkbox
            label="Pierwsza praca"
            description="W roku podjęcia pierwszej pracy urlop nabywa się z upływem każdego miesiąca (art. 153 KP)."
            mt={{ sm: 'xl' }}
            {...form.getInputProps('isFirstJob', { type: 'checkbox' })}
          />
        </SimpleGrid>
        <Select
          label="Wymiar czasu pracy"
          description={
            'Norma czasu pracy i urlop są proporcjonalne do etatu (art. 154 § 2 KP). Zmiana w trakcie roku ' +
            'przelicza urlop całego roku – za miesiące przed zmianą dodaj korektę urlopu.'
          }
          data={workingTimeOptions(employee)}
          allowDeselect={false}
          required
          {...form.getInputProps('workingTime')}
        />

        <Group justify="flex-end" mt="sm">
          <Button variant="default" onClick={onDone}>
            Anuluj
          </Button>
          <Button type="submit" loading={save.isPending}>
            {isNew ? 'Dodaj pracownika' : 'Zapisz'}
          </Button>
        </Group>
      </Stack>
    </form>
  )
}

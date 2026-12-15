import { Alert, Button, Group, Modal, Select, SimpleGrid, Stack, Text, TextInput } from '@mantine/core'
import { useForm } from '@mantine/form'
import { useQuery } from '@tanstack/react-query'
import { getErrorMessage } from '../../api/client'
import { useNotifyingMutation } from '../../api/useNotifyingMutation'
import { useAuth } from '../../auth/AuthContext'
import { approvalKeys } from '../approvals/api'
import { employeeKeys, employeesApi, fullName } from '../employees/api'
import { addDays, businessToday, isIsoDate } from '../timeTracking/week'
import { deputiesApi, deputyKeys } from './api'
import { deputyPeriodProblem } from './deputies'

interface DeputyAssignmentModalProps {
  opened: boolean
  onClose: () => void
  /** Let the user choose whom the deputy stands in for (HR); otherwise it is the signed-in user. */
  choosePrincipal?: boolean
}

export function DeputyAssignmentModal({ opened, onClose, choosePrincipal = false }: DeputyAssignmentModalProps) {
  return (
    <Modal opened={opened} onClose={onClose} title="Wyznacz zastępcę">
      {opened && <DeputyAssignmentForm choosePrincipal={choosePrincipal} onDone={onClose} />}
    </Modal>
  )
}

interface FormValues {
  principalId: string | null
  deputyId: string | null
  startDate: string
  endDate: string
}

/** Search filters for all active employees: the directory leaves former ones out by default. */
const activeEmployees = {}

function DeputyAssignmentForm({ choosePrincipal, onDone }: { choosePrincipal: boolean; onDone: () => void }) {
  const { user } = useAuth()
  const today = businessToday()
  const employees = useQuery({
    queryKey: employeeKeys.search(activeEmployees),
    queryFn: () => employeesApi.search(activeEmployees),
  })

  const form = useForm<FormValues>({
    mode: 'controlled',
    initialValues: { principalId: null, deputyId: null, startDate: today, endDate: addDays(today, 6) },
    validate: {
      principalId: (value) => (!choosePrincipal || value ? null : 'Wybierz, kogo zastępca zastępuje'),
      deputyId: (value) => (value ? null : 'Wybierz zastępcę'),
      startDate: (value) => (isIsoDate(value) ? null : 'Podaj pierwszy dzień'),
      endDate: (value) => (isIsoDate(value) ? null : 'Podaj ostatni dzień'),
    },
  })
  const { principalId, startDate, endDate } = form.values
  const principal = choosePrincipal ? principalId : (user?.employeeId ?? null)

  const options = (employees.data ?? []).map((employee) => ({ value: employee.id, label: fullName(employee) }))
  const deputyOptions = options.filter((option) => option.value !== principal)
  const problem =
    isIsoDate(startDate) && isIsoDate(endDate) ? deputyPeriodProblem({ startDate, endDate, today }) : null

  const save = useNotifyingMutation({
    mutationFn: (values: FormValues) =>
      deputiesApi.create({
        principalId: choosePrincipal ? values.principalId : null,
        deputyId: values.deputyId!,
        startDate: values.startDate,
        endDate: values.endDate,
      }),
    invalidates: [deputyKeys.all, approvalKeys.all],
    successMessage: 'Wyznaczono zastępcę.',
    onSuccess: onDone,
  })

  const changePrincipal = (value: string | null) => {
    form.setFieldValue('principalId', value)
    if (value !== null && value === form.values.deputyId) form.setFieldValue('deputyId', null)
  }

  const changeStartDate = (value: string) => {
    form.setFieldValue('startDate', value)
    if (isIsoDate(value) && (!isIsoDate(endDate) || endDate < value)) form.setFieldValue('endDate', value)
  }

  return (
    <form
      onSubmit={form.onSubmit((values) => {
        if (problem === null) save.mutate(values)
      })}
    >
      <Stack>
        {save.isError && <Alert color="red">{getErrorMessage(save.error)}</Alert>}
        {employees.isError && <Alert color="red">{getErrorMessage(employees.error)}</Alert>}

        <Text size="sm" c="dimmed">
          W tym okresie zastępca zatwierdza timesheety i wnioski o nieobecność bezpośrednich podwładnych osoby
          zastępowanej. Osoba zastępowana zachowuje swoje uprawnienia. Zastępca dostanie powiadomienie.
        </Text>

        {choosePrincipal && (
          <Select
            label="Osoba zastępowana"
            placeholder="Wybierz przełożonego"
            required
            searchable
            nothingFoundMessage="Nie znaleziono pracownika"
            data={options}
            {...form.getInputProps('principalId')}
            onChange={changePrincipal}
          />
        )}
        <Select
          label="Zastępca"
          placeholder="Wybierz pracownika"
          required
          searchable
          nothingFoundMessage="Nie znaleziono pracownika"
          data={deputyOptions}
          {...form.getInputProps('deputyId')}
        />
        <SimpleGrid cols={{ base: 1, xs: 2 }}>
          <TextInput
            label="Od"
            type="date"
            required
            min={today}
            {...form.getInputProps('startDate')}
            onChange={(event) => changeStartDate(event.currentTarget.value)}
          />
          <TextInput label="Do" type="date" required min={startDate} {...form.getInputProps('endDate')} />
        </SimpleGrid>
        {problem && (
          <Text size="sm" c="red">
            {problem}
          </Text>
        )}

        <Group justify="flex-end" mt="sm">
          <Button variant="default" onClick={onDone}>
            Anuluj
          </Button>
          <Button type="submit" loading={save.isPending} disabled={problem !== null}>
            Wyznacz zastępcę
          </Button>
        </Group>
      </Stack>
    </form>
  )
}

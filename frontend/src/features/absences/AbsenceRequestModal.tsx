import { Alert, Button, Group, Loader, Modal, Paper, Select, SimpleGrid, Stack, Text, TextInput, Textarea } from '@mantine/core'
import { useForm } from '@mantine/form'
import { useQuery } from '@tanstack/react-query'
import { getErrorMessage } from '../../api/client'
import { useNotifyingMutation } from '../../api/useNotifyingMutation'
import { formatDate } from '../../format'
import { approvalKeys } from '../approvals/api'
import { firstYear, lastYear, useCalendarDays } from '../calendar/api'
import { businessToday, isIsoDate } from '../timeTracking/week'
import {
  absenceTypeHints,
  absenceTypeLabels,
  absenceTypes,
  formatHours,
  limitCheck,
  periodProblem,
} from './absenceTypes'
import { absenceKeys, absencesApi, type AbsenceRequest, type AbsenceType } from './api'

const commentMaxLength = 1000

interface AbsenceRequestModalProps {
  opened: boolean
  onClose: () => void
  /** The first day the form proposes. */
  initialDate: string
  onCreated?: (request: AbsenceRequest) => void
}

export function AbsenceRequestModal({ opened, onClose, initialDate, onCreated }: AbsenceRequestModalProps) {
  return (
    <Modal opened={opened} onClose={onClose} title="Nowy wniosek o nieobecność" size="lg">
      {opened && (
        <AbsenceRequestForm
          initialDate={initialDate}
          onDone={(request) => {
            onCreated?.(request)
            onClose()
          }}
          onCancel={onClose}
        />
      )}
    </Modal>
  )
}

interface FormValues {
  type: AbsenceType | null
  startDate: string
  endDate: string
  comment: string
}

function AbsenceRequestForm({
  initialDate,
  onDone,
  onCancel,
}: {
  initialDate: string
  onDone: (request: AbsenceRequest) => void
  onCancel: () => void
}) {
  const today = businessToday()
  const form = useForm<FormValues>({
    mode: 'controlled',
    initialValues: { type: 'AnnualLeave', startDate: initialDate, endDate: initialDate, comment: '' },
    validate: {
      type: (value) => (value ? null : 'Wybierz rodzaj nieobecności'),
      startDate: (value) => (isIsoDate(value) ? null : 'Podaj pierwszy dzień'),
      endDate: (value) => (isIsoDate(value) ? null : 'Podaj ostatni dzień'),
    },
  })
  const { type, startDate, endDate } = form.values

  const datesGiven = isIsoDate(startDate) && isIsoDate(endDate)
  const problem = datesGiven ? periodProblem({ type, startDate, endDate, today }) : null
  const year = Number(startDate.slice(0, 4))
  const periodValid = datesGiven && endDate >= startDate && startDate.slice(0, 4) === endDate.slice(0, 4)
  const yearSupported = year >= firstYear && year <= lastYear

  const calendar = useCalendarDays(startDate, endDate, { enabled: periodValid && yearSupported })
  const balance = useQuery({
    queryKey: absenceKeys.balance(year),
    queryFn: () => absencesApi.getBalance(year),
    enabled: periodValid && yearSupported,
  })

  const days = calendar.data ? [...calendar.data.values()] : undefined
  const workingDays = days?.filter((day) => day.isWorkingDay).length
  const holidays = days?.filter((day) => day.holiday !== null) ?? []
  const periodClosed = days?.some((day) => day.isPeriodClosed) ?? false
  const limit = type && workingDays && balance.data ? limitCheck(type, workingDays, balance.data) : null

  const blocker =
    problem ??
    (!yearSupported && datesGiven ? `Wnioski można składać na lata ${firstYear}–${lastYear}.` : null) ??
    (workingDays === 0 ? 'W wybranym okresie nie ma dni roboczych.' : null) ??
    (periodClosed ? 'Okres rozliczeniowy tych dni jest zamknięty – nie można w nim dodawać nieobecności.' : null)

  const save = useNotifyingMutation({
    mutationFn: (values: FormValues) =>
      absencesApi.create({
        type: values.type!,
        startDate: values.startDate,
        endDate: values.endDate,
        comment: values.comment.trim() || null,
      }),
    invalidates: [absenceKeys.all, approvalKeys.all],
    successMessage: 'Wysłano wniosek do zatwierdzenia.',
    onSuccess: onDone,
  })

  const changeStartDate = (value: string) => {
    form.setFieldValue('startDate', value)
    // Most absences are short: keep the end on or after the start.
    if (isIsoDate(value) && (!isIsoDate(endDate) || endDate < value)) form.setFieldValue('endDate', value)
  }

  return (
    <form
      onSubmit={form.onSubmit((values) => {
        if (blocker === null) save.mutate(values)
      })}
    >
      <Stack>
        {save.isError && <Alert color="red">{getErrorMessage(save.error)}</Alert>}

        <Select
          label="Rodzaj"
          required
          allowDeselect={false}
          data={absenceTypes.map((value) => ({ value, label: absenceTypeLabels[value] }))}
          description={type ? absenceTypeHints[type] : undefined}
          inputWrapperOrder={['label', 'input', 'description', 'error']}
          {...form.getInputProps('type')}
        />
        <SimpleGrid cols={{ base: 1, xs: 2 }}>
          <TextInput
            label="Od"
            type="date"
            required
            {...form.getInputProps('startDate')}
            onChange={(event) => changeStartDate(event.currentTarget.value)}
          />
          <TextInput label="Do" type="date" required min={startDate} {...form.getInputProps('endDate')} />
        </SimpleGrid>

        <Paper withBorder p="sm" radius="md" bg="var(--mantine-color-gray-light)">
          {blocker ? (
            <Text size="sm" c="red">
              {blocker}
            </Text>
          ) : calendar.isFetching || balance.isFetching ? (
            <Loader size="xs" />
          ) : calendar.isError ? (
            <Text size="sm" c="red">
              {getErrorMessage(calendar.error)}
            </Text>
          ) : workingDays === undefined ? (
            <Text size="sm" c="dimmed">
              Podaj daty, aby zobaczyć liczbę dni roboczych.
            </Text>
          ) : (
            <Stack gap={4}>
              <Text size="sm">
                Dni robocze: <b>{workingDays}</b>
                {balance.data && `, czyli ${formatHours(workingDays * balance.data.dailyMinutes)} pracy`}
              </Text>
              {holidays.length > 0 && (
                <Text size="sm" c="dimmed">
                  Święta w tym okresie: {holidays.map((day) => `${formatDate(day.date)} ${day.holiday}`).join(', ')}
                </Text>
              )}
              {limit && (
                <Text size="sm" c={limit.exceeded ? 'red' : 'dimmed'}>
                  {limit.message}
                </Text>
              )}
            </Stack>
          )}
        </Paper>

        <Textarea
          label="Komentarz dla przełożonego"
          autosize
          minRows={2}
          maxLength={commentMaxLength}
          {...form.getInputProps('comment')}
        />

        <Group justify="flex-end" mt="sm">
          <Button variant="default" onClick={onCancel}>
            Anuluj
          </Button>
          <Button type="submit" loading={save.isPending} disabled={blocker !== null}>
            Wyślij wniosek
          </Button>
        </Group>
      </Stack>
    </form>
  )
}

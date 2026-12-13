import { Alert, Button, Group, Modal, Select, SimpleGrid, Stack, TextInput } from '@mantine/core'
import { useForm } from '@mantine/form'
import { useQuery } from '@tanstack/react-query'
import { getErrorMessage } from '../../api/client'
import { useNotifyingMutation } from '../../api/useNotifyingMutation'
import { timeTrackingApi, timeTrackingKeys, type SaveTimeEntryRequest, type TimeEntry } from './api'
import { projectOptions } from './projectOptions'
import { isIsoDate } from './week'

/** What the form starts with for a new entry. */
export interface NewEntryDefaults {
  date: string
  /** HH:mm */
  startTime: string
  /** HH:mm */
  endTime: string
}

interface TimeEntryFormModalProps {
  opened: boolean
  onClose: () => void
  /** Entry to edit; a new entry is created when omitted. */
  entry?: TimeEntry
  defaults?: NewEntryDefaults
}

export function TimeEntryFormModal({ opened, onClose, entry, defaults }: TimeEntryFormModalProps) {
  return (
    <Modal opened={opened} onClose={onClose} title={entry ? 'Edycja wpisu' : 'Nowy wpis'} size="lg">
      {opened && <TimeEntryForm key={entry?.id ?? 'new'} entry={entry} defaults={defaults} onDone={onClose} />}
    </Modal>
  )
}

interface FormValues {
  projectId: string | null
  description: string
  date: string
  startTime: string
  endTime: string
}

/** Time inputs give HH:mm (or HH:mm:ss); the API takes HH:mm:ss. */
const toApiTime = (time: string) => `${time.slice(0, 5)}:00`

function TimeEntryForm({
  entry,
  defaults,
  onDone,
}: {
  entry?: TimeEntry
  defaults?: NewEntryDefaults
  onDone: () => void
}) {
  const projects = useQuery({ queryKey: timeTrackingKeys.projects, queryFn: timeTrackingApi.getProjects })

  const form = useForm<FormValues>({
    mode: 'controlled',
    initialValues: {
      projectId: entry?.project.id ?? null,
      description: entry?.description ?? '',
      date: entry?.date ?? defaults?.date ?? '',
      startTime: entry?.startTime.slice(0, 5) ?? defaults?.startTime ?? '',
      endTime: entry?.endTime?.slice(0, 5) ?? defaults?.endTime ?? '',
    },
    validate: {
      projectId: (value) => (value ? null : 'Wybierz projekt'),
      description: (value) => (value.trim() ? null : 'Opisz wykonaną pracę'),
      date: (value) => (isIsoDate(value) ? null : 'Podaj datę'),
      startTime: (value) => (value ? null : 'Podaj godzinę rozpoczęcia'),
      endTime: (value, values) => {
        if (!value) return 'Podaj godzinę zakończenia'
        // 00:00 is midnight at the end of the day, so it is later than any start.
        const end = value.slice(0, 5)
        return end !== '00:00' && end <= values.startTime.slice(0, 5) ? 'Koniec musi być później niż początek' : null
      },
    },
  })

  const save = useNotifyingMutation({
    mutationFn: (values: FormValues) => {
      const request: SaveTimeEntryRequest = {
        projectId: values.projectId!,
        description: values.description.trim(),
        date: values.date,
        startTime: toApiTime(values.startTime),
        endTime: toApiTime(values.endTime),
      }
      return entry ? timeTrackingApi.updateEntry(entry.id, request) : timeTrackingApi.createEntry(request)
    },
    invalidates: [timeTrackingKeys.all],
    successMessage: entry ? 'Zapisano zmiany.' : 'Dodano wpis.',
    onSuccess: onDone,
  })

  return (
    <form onSubmit={form.onSubmit((values) => save.mutate(values))}>
      <Stack>
        {save.isError && <Alert color="red">{getErrorMessage(save.error)}</Alert>}

        <Select
          label="Projekt"
          placeholder="Wybierz projekt"
          required
          searchable
          data={projectOptions(projects.data ?? [], entry)}
          nothingFoundMessage="Nie znaleziono projektu"
          {...form.getInputProps('projectId')}
        />
        <TextInput label="Opis" required maxLength={500} data-autofocus {...form.getInputProps('description')} />
        <SimpleGrid cols={{ base: 1, xs: 3 }}>
          <TextInput label="Data" type="date" required {...form.getInputProps('date')} />
          <TextInput label="Od" type="time" required {...form.getInputProps('startTime')} />
          <TextInput
            label="Do"
            type="time"
            required
            description="00:00 to północ na koniec dnia"
            inputWrapperOrder={['label', 'input', 'description', 'error']}
            {...form.getInputProps('endTime')}
          />
        </SimpleGrid>

        <Group justify="flex-end" mt="sm">
          <Button variant="default" onClick={onDone}>
            Anuluj
          </Button>
          <Button type="submit" loading={save.isPending}>
            {entry ? 'Zapisz' : 'Dodaj wpis'}
          </Button>
        </Group>
      </Stack>
    </form>
  )
}
